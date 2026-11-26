using Application.Common.Models;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using Domain.Entities_Views;
using MediatR;

namespace Application.Features.Customers.Commands.CreateCustomerReceipt;


/// <summary>
/// هذا المايسترو (Handler) مسؤول عن معالجة "سندات القبض المستقلة" لسداد مديونيات العملاء القديمة:
/// 1. المرحلة الأولى (في الرام وخارج الترانزاكشن):
///    - التحقق من صلاحية الوردية وملكيتها للكاشير الحالي.
///    - جلب أسعار الصرف وطرق الدفع من الـ Cache وفحص العملات الأجنبية.
///    - جلب الحسابات البنكية دفعة واحدة (Bulk Fetch) وفحص توافقها مع طرق الدفع، ومنع تكرار رقم المرجع (ReferenceNumber).
/// 2. المرحلة الثانية (داخل الترانزاكشن لمنع التزامن Concurrency):
///    - فحص رصيد مديونية العميل الفعلي من الـ View والتأكد أن المبلغ المدفوع لا يتجاوزه.
///    - جلب فواتير العميل غير المسددة (سواء المحددة من العميل أو جميع الفواتير بنظام الأقدم فالأقدم FIFO).
///    - التحقق من سلامة البيانات المحاسبية للتخصيصات السابقة.
///    - إنشاء حزمة الدفع (PaymentBatch) وسندات القبض (CashTransactions) وتوزيع المبالغ على الفواتير (PaymentAllocations) وتحديث حالة كل فاتورة.
/// </summary>



public class CreateCustomerReceiptCommandHandler : IRequestHandler<CreateCustomerReceiptCommand, Result<string>>
{
    private readonly IGenericRepository<CashTransaction> _cashTransRepo;
    private readonly IGenericRepository<PaymentBatch> _batchRepo;
    private readonly IGenericRepository<PaymentAllocation> _allocationRepo;
    private readonly IGenericRepository<Order> _orderRepo;
    private readonly IGenericRepository<Period> _periodRepo;
    private readonly IGenericRepository<FinancialAccount> _financialAccountRepo;
    private readonly ICustomerRepository _customerRepo;
    private readonly IExchangeRateCacheService _exchangeCache;
    private readonly IPaymentMethodCacheService _paymentMethodCache;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IOpeningBalanceRepository _openingBalanceRepo;
    private readonly IGenericRepository<View_CustomerOutstandingInvoices> _outstandingViewRepo;
    private readonly IDateTimeProvider _dateTime;

    public CreateCustomerReceiptCommandHandler(
        IGenericRepository<CashTransaction> cashTransRepo,
        IGenericRepository<PaymentBatch> batchRepo,
        IGenericRepository<PaymentAllocation> allocationRepo,
        IGenericRepository<Order> orderRepo,
        IGenericRepository<Period> periodRepo,
        IGenericRepository<FinancialAccount> financialAccountRepo,
        ICustomerRepository customerRepo,
        IExchangeRateCacheService exchangeCache,
        IPaymentMethodCacheService paymentMethodCache,
        ICurrentUserService currentUser,
        IUnitOfWork unitOfWork,
        IOpeningBalanceRepository openingBalanceRepo,
        IGenericRepository<View_CustomerOutstandingInvoices> ViewcustomerOutstandingInvoice,
        IDateTimeProvider dateTime
        )
    {
        _cashTransRepo = cashTransRepo;
        _batchRepo = batchRepo;
        _allocationRepo = allocationRepo;
        _orderRepo = orderRepo;
        _periodRepo = periodRepo;
        _financialAccountRepo = financialAccountRepo;
        _customerRepo = customerRepo;
        _exchangeCache = exchangeCache;
        _paymentMethodCache = paymentMethodCache;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _openingBalanceRepo = openingBalanceRepo;
        _outstandingViewRepo = ViewcustomerOutstandingInvoice;
        _dateTime = dateTime;
    }

   
    public async Task<Result<string>> Handle(CreateCustomerReceiptCommand request, CancellationToken cancellationToken)
    {
        // استخراج رقم الكاشير المسجل دخوله حالياً من التوكن (JWT)
        int cashierId = _currentUser.UserId;

        if (cashierId <= 0) return Result<string>.Failure("بيانات المستخدم غير صالحة.", 401);

        // =========================================================
        // 🛡️ 0. الحماية من الضغطة المزدوجة (Idempotency Check)
        // =========================================================
        // نسأل قاعدة البيانات: هل تم حفظ حزمة دفع بنفس هذا المفتاح مسبقاً؟
        // نستخدم (int?) لكي يرجع null إذا لم يجده، ويرجع رقم الحزمة إذا وجده

        var existingBatchId = await _batchRepo.GetAsync(
            predicate: b => b.IdempotencyKey == request.IdempotencyKey,
            selector: b => (int?)b.PaymentBatchID
        );

        // إذا كان موجوداً مسبقاً، نُرجع رقم السند السابق فوراً بـ 200 OK دون إعادة خصم الفلوس!
        if (existingBatchId.HasValue)
        {
            return Result<string>.SuccessWithNote(
                $"REC-{existingBatchId.Value}",
                true,
                "تم تنفيذ سند القبض مسبقاً.");
        }

        // =========================================================
        // 🕵️‍♂️ القسم 1: التحقق من الوردية، الكاش، والعملات الأجنبية
        // =========================================================

        // 1. فحص الوردية وملكيتها للكاشير الحالي
        var period = await _periodRepo.GetAsync(
            predicate: p => p.PeriodId == request.PeriodId,
            selector: s => new { s.IsClosed, s.IsActive, s.OpenedByUserId }
        );

        // إذا كانت الوردية غير موجودة، أو مغلقة، أو معطلة -> نرفض العملية فوراً
        if (period == null || period.IsClosed || !period.IsActive)
            return Result<string>.Failure("عفواً، وردية العمل المحددة غير صالحة أو تم إغلاقها.");

        // حماية أمنية: منع الكاشير من تسجيل سند قبض في وردية مفتوحة باسم كاشير آخر
        if (period.OpenedByUserId != cashierId)
            return Result<string>.Failure("عفواً، لا يمكنك قبض أموال على وردية تخص موظفاً آخر!");

        // 2. جلب أسعار الصرف وطرق الدفع من الذاكرة المخبأة (RAM Cache) بسرعة O(1)
        var activeExchangeRates = await _exchangeCache.GetActiveRatesAsync();
        var paymentMethods = await _paymentMethodCache.GetActivePaymentMethodsAsync();

        // حماية: التأكد أن النظام يحتوي على طرق دفع مفعلة
        if (paymentMethods == null || paymentMethods.Count == 0)
            return Result<string>.Failure("خطأ نظام: لا توجد طرق دفع مفعلة في النظام!");

        // 3. استخراج العملات الأجنبية (غير الريال اليمني CurrencyConsts.YER) المستخدمة في دفعات السند
        var requiredForeignCurrencies = request.Payments
            .Where(p => p.CurrencyId != CurrencyConsts.YER)
            .Select(p => p.CurrencyId)
            .Distinct()
            .ToList();

        // إذا كان العميل يدفع بعملة أجنبية (مثل السعودي أو الدولار)، نتأكد أن لها سعر صرف فعال اليوم وأكبر من الصفر
        if (requiredForeignCurrencies.Any())
        {
            if (activeExchangeRates == null || activeExchangeRates.Count == 0)
                return Result<string>.Failure("توجد دفعات بعملة أجنبية، ولكن لا توجد أسعار صرف مفعلة في النظام!");

            var missingCurrencies = requiredForeignCurrencies
                .Where(c => !activeExchangeRates.TryGetValue(c, out decimal rate) || rate <= 0)
                .ToList();

            if (missingCurrencies.Any())
                return Result<string>.Failure($"العملات الأجنبية التالية غير مسعرة في النظام: {string.Join(", ", missingCurrencies)}");
        }

        // =========================================================
        // 🏦 القسم 2: فحص الحسابات البنكية، المراجع، وحساب إجمالي السند
        // =========================================================

        // 4. استخراج جميع الحسابات المالية المستخدمة في السند (بما فيها الصندوق النقدي الرئيسي 1) لفحصها دفعة واحدة!
        var allUsedAccountIds = request.Payments
            .Select(p => p.MethodId == PaymentMethodConsts.Cash ? SystemAccountConsts.MainCashAccountId : p.AccountId)
            .Distinct()
            .ToList();

        var fetchedAccounts = await _financialAccountRepo.GetAllAsync(
            predicate: a => allUsedAccountIds.Contains(a.AccountId),
            selector: a => new { a.AccountId, a.IsActive, a.AccountTypeId }
        );
        var accountsDict = fetchedAccounts.ToDictionary(a => a.AccountId, a => (a.IsActive, a.AccountTypeId));


        // 5. فحص عدم تكرار ثلاثية (MethodId + AccountId + ReferenceNumber) في قاعدة البيانات
        var incomingReferences = request.Payments
            .Where(p => !string.IsNullOrWhiteSpace(p.ReferenceNumber))
            .Select(p => p.ReferenceNumber!.Trim())
            .Distinct()
            .ToList();

        if (incomingReferences.Any())
        {
            var existingAccountRefs = await _cashTransRepo.GetAllAsync(
                predicate: ct => ct.IsActive && ct.ReferenceNumber != null && incomingReferences.Contains(ct.ReferenceNumber),
                selector: ct => new { ct.MethodId, ct.AccountId, ct.ReferenceNumber } // 👈 جلبنا MethodId أيضاً
            );

            var duplicateRefs = request.Payments
                .Where(p => !string.IsNullOrWhiteSpace(p.ReferenceNumber) &&
                            existingAccountRefs.Any(e =>
                                e.MethodId == p.MethodId &&
                                e.AccountId == (p.MethodId == PaymentMethodConsts.Cash ? SystemAccountConsts.MainCashAccountId : p.AccountId) &&
                                e.ReferenceNumber!.Equals(p.ReferenceNumber.Trim(), StringComparison.OrdinalIgnoreCase)))
                .Select(p => p.ReferenceNumber)
                .Distinct()
                .ToList();

            if (duplicateRefs.Any())
                return Result<string>.Failure($"أرقام المراجع التالية مسجلة مسبقاً لنفس الحساب وطريقة الدفع: {string.Join(", ", duplicateRefs)}");
        }

        // 6. فحص كل دفعة (بما فيها الصندوق النقدي الرئيسي) وحساب إجمالي السند باليمني
        decimal totalReceiptAmountYER = 0;
        foreach (var pay in request.Payments)
        {
            if (!paymentMethods.TryGetValue(pay.MethodId, out var method))
                return Result<string>.Failure($"طريقة الدفع رقم {pay.MethodId} غير مفعلة أو غير موجودة.");

            if (method.RequiresReference == true && string.IsNullOrWhiteSpace(pay.ReferenceNumber))
                return Result<string>.Failure($"عفواً، طريقة الدفع ({method.MethodName}) تتطلب إدخال رقم العملية كمرجع!");

            int finalAccountId = pay.MethodId == PaymentMethodConsts.Cash
                ? SystemAccountConsts.MainCashAccountId
                : pay.AccountId;

            // ✅ الآن نفحص جميع الحسابات (حتى الصندوق النقدي الرئيسي 1 نتأكد أنه موجود ومفعل ونوعه كاش!)
            if (!accountsDict.TryGetValue(finalAccountId, out var accountInfo) || !accountInfo.IsActive)
                return Result<string>.Failure($"الحساب المالي رقم {finalAccountId} غير موجود أو معطل.");

            if (!FinancialRoutingHelper.IsAccountCompatibleWithMethod(pay.MethodId, accountInfo.AccountTypeId))
                return Result<string>.Failure($"الحساب المالي المختار لا يتوافق مع طريقة الدفع ({method.MethodName})!");

            decimal rate = pay.CurrencyId != CurrencyConsts.YER ? activeExchangeRates[pay.CurrencyId] : 1m;
            decimal payAmountYER = MoneyCalculator.RoundDecimal(pay.Amount * rate);
            totalReceiptAmountYER = MoneyCalculator.RoundDecimal(totalReceiptAmountYER + payAmountYER);
        }

        // =========================================================
        // 🔒 القسم 3: فتح الـ Transaction وفحص مديونية العميل وفواتيره
        // =========================================================

        // نفتح الترانزاكشن هنا قبل قراءة رصيد العميل والفواتير لمنع أي كاشير آخر من السداد لنفس العميل في نفس اللحظة (Concurrency)
        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
             // 1. جلب بيانات العميل ورصيد ديونه الفعلي اللحظي من الـ View (View_CustomerFullDetails)
               var customerInfo = await _customerRepo.GetCustomerDetailsWithBalanceAsync(request.CustomerId);

            // إذا كان العميل غير موجود أو تم إيقاف حسابه -> نتراجع عن الترانزاكشن ونرفض العملية
            if (customerInfo == null || !customerInfo.IsActive)
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<string>.Failure("العميل المحدد غير موجود أو حسابه موقوف.");
            }
            // إذا كان صافي رصيد العميل (NetBalance) صفراً أو بالسالب -> يعني ليس عليه أي ديون مستحقة!
            if (customerInfo.NetBalance <= 0)
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<string>.Failure($"العميل ({customerInfo.Name}) ليس عليه أي مديونية مستحقة للسداد!");
            }
            // حماية محاسبية: منع قبض مبلغ أكبر من إجمالي الدين المسجل على العميل
            if (totalReceiptAmountYER > customerInfo.NetBalance)
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<string>.Failure(
                    $"المبلغ المدفوع ({totalReceiptAmountYER} ريال) أكبر من إجمالي مديونية العميل الحالية ({customerInfo.NetBalance} ريال)!");
            }

            // 2. فحص هل حدد الكاشير فواتير معينة، أم تركها فارغة لوضع FIFO العام
            bool hasSpecificInvoices = request.SpecificInvoiceIdsToPay != null && request.SpecificInvoiceIdsToPay.Any();
            var targetInvoiceIds = hasSpecificInvoices
                ? request.SpecificInvoiceIdsToPay!.Distinct().ToList()
                : new List<int>();

            // 3. جلب الفواتير المستحقة بدينها الحقيقي الصافي من View_CustomerOutstandingInvoices
            // (يحسب تلقائياً: الأصل - المرتجعات - المدفوعات + المسترد نقداً)
            var outstandingRows = await _outstandingViewRepo.GetAllAsync(
                predicate: v => v.CustomerID == request.CustomerId
                             && (!hasSpecificInvoices || targetInvoiceIds.Contains(v.OrderID)),
                selector: v => new { v.OrderID, v.ReceiptNumber, v.OrderDate, v.RemainingDebtYER },
                orderBy: q => q.OrderBy(v => v.OrderDate).ThenBy(v => v.OrderID)
            );

            if (hasSpecificInvoices && outstandingRows.Count != targetInvoiceIds.Count)
            {
                var foundIds = outstandingRows.Select(v => v.OrderID);
                var invalidIds = targetInvoiceIds.Except(foundIds);
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<string>.Failure(
                    $"الفواتير التالية غير موجودة، أو لا تخص هذا العميل، أو تم سدادها مسبقاً: {string.Join(", ", invalidIds)}");
            }

            // ترتيب الفواتير (حسب ترتيب المستخدم إن حدد فواتير معينة، أو FIFO بالتاريخ)
            var orderedUnpaidInvoices = hasSpecificInvoices
                ? outstandingRows.OrderBy(v => targetInvoiceIds.IndexOf(v.OrderID)).ToList()
                : outstandingRows.ToList();

            var unpaidOrderIds = orderedUnpaidInvoices.Select(v => v.OrderID).ToList();

            // جلب كيانات الفواتير Tracked فقط لتحديث PaymentStatusId عند إتمام السداد
            var trackedOrdersMap = unpaidOrderIds.Count > 0
                ? (await _orderRepo.GetListTrackedAsync(o => unpaidOrderIds.Contains(o.OrderId)))
                    .ToDictionary(o => o.OrderId)
                : new Dictionary<int, Order>();

            // قاموس المتبقي الفعلي لكل فاتورة (OrderId -> RemainingDebtYER)
            var remainingDebtPerOrder = orderedUnpaidInvoices.ToDictionary(
                v => v.OrderID,
                v => MoneyCalculator.RoundDecimal(v.RemainingDebtYER));

            // 4. الرصيد الافتتاحي المتبقي (في حالة السداد العام FIFO فقط)
            int? activeOpeningBalanceId = null;
            decimal remainingOpeningBalanceYER = 0;

            if (!hasSpecificInvoices)
            {
                var openingBalanceRecord = await _openingBalanceRepo.GetAsync(
                    predicate: ob => ob.CustomerId == request.CustomerId && ob.IsActive,
                    selector: ob => new { ob.BalanceId, ob.Amount }
                );

                if (openingBalanceRecord != null)
                {
                    var paidOnOpeningList = await _allocationRepo.GetAllAsync(
                        predicate: a => a.OpeningBalanceID == openingBalanceRecord.BalanceId
                                     && a.IsActive
                                     && a.CashTransaction.IsIncome
                                     && a.CashTransaction.CashFlowDirection == CashFlowDirections.In
                                     && a.CashTransaction.IsActive
                                     && a.PaymentBatch.IsActive,
                        selector: a => a.AllocatedAmount
                    );

                    decimal alreadyPaidOnOpening = MoneyCalculator.RoundDecimal(paidOnOpeningList.Sum());
                    if (alreadyPaidOnOpening > openingBalanceRecord.Amount)
                    {
                        await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                        return Result<string>.Failure("خطأ سلامة بيانات: التخصيصات السابقة على الرصيد الافتتاحي للعميل تتجاوز قيمته!");
                    }

                    remainingOpeningBalanceYER = MoneyCalculator.RoundDecimal(openingBalanceRecord.Amount - alreadyPaidOnOpening);
                    if (remainingOpeningBalanceYER > 0)
                        activeOpeningBalanceId = openingBalanceRecord.BalanceId;
                }
            }
            else
            {
                decimal totalRemainingOnSelected = MoneyCalculator.RoundDecimal(remainingDebtPerOrder.Values.Sum());

                if (totalReceiptAmountYER > totalRemainingOnSelected)
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<string>.Failure(
                        $"المبلغ المدفوع ({totalReceiptAmountYER} ريال) أكبر من مجموع المتبقي على الفواتير المحددة ({totalRemainingOnSelected} ريال)!");
                }
            }
            // =========================================================
            // 💰 القسم 4: حفظ السند، توزيع المبلغ (الرصيد الافتتاحي أولاً ثم الفواتير FIFO)، والاعتماد
            // =========================================================
            DateTime now = _dateTime.Now;

            var paymentBatch = new PaymentBatch
            {
                IdempotencyKey = request.IdempotencyKey,
                PeriodID = request.PeriodId,
                CustomerID = request.CustomerId,
                BatchType = BatchTypes.CustomerReceipt,
                BatchDate = now,
                Notes = string.IsNullOrWhiteSpace(request.Notes)
                    ? $"سند قبض سداد مديونية من العميل {customerInfo.Name}"
                    : request.Notes.Trim(),
                IsActive = true,
                CreatedAt = now,
                CreatedBy = cashierId,
                LastModified = now,
                UserModified = cashierId
            };

            await _batchRepo.AddAsync(paymentBatch);

            decimal totalAllocatedAmountYER = 0m;

            foreach (var pay in request.Payments)
            {
                decimal exchangeRate = pay.CurrencyId != CurrencyConsts.YER ? activeExchangeRates[pay.CurrencyId] : 1m;
                decimal currentPaymentYER = MoneyCalculator.RoundDecimal(pay.Amount * exchangeRate);
                int finalAccountId = pay.MethodId == PaymentMethodConsts.Cash
                    ? SystemAccountConsts.MainCashAccountId
                    : pay.AccountId;

                var cashIn = new CashTransaction
                {
                    PeriodId = request.PeriodId,
                    PaymentBatch = paymentBatch,
                    CurrencyId = pay.CurrencyId,
                    OriginalAmount = pay.Amount,
                    ExchangeRateUsed = exchangeRate,
                    AmountYer = currentPaymentYER,
                    MethodId = pay.MethodId,
                    AccountId = finalAccountId,
                    CustomerId = request.CustomerId,
                    TransactionType = TransactionTypes.Receipt,
                    CashFlowDirection = CashFlowDirections.In,
                    IsIncome = true,
                    TransactionDate = now,
                    ReferenceNumber = string.IsNullOrWhiteSpace(pay.ReferenceNumber) ? null : pay.ReferenceNumber.Trim(),
                    Notes = string.IsNullOrWhiteSpace(request.Notes)
                        ? $"سند قبض سداد دين - العميل رقم {request.CustomerId}"
                        : request.Notes.Trim(),
                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = cashierId,
                    LastModified = now,
                    UserModified = cashierId
                };

                await _cashTransRepo.AddAsync(cashIn);

                decimal remainingFromThisPaymentYER = currentPaymentYER;

                // =========================================================
                // 🌟 ج-1) أولاً: سداد الرصيد الافتتاحي للعميل (الأقدم تاريخياً - FIFO)
                // (يعمل فقط في السداد العام عند عدم تحديد فواتير معينة SpecificInvoiceIdsToPay)
                // =========================================================
                if (!hasSpecificInvoices &&
                    remainingFromThisPaymentYER > 0m &&
                    activeOpeningBalanceId.HasValue &&
                    remainingOpeningBalanceYER > 0m)
                {
                    decimal amountForOpening = Math.Min(remainingFromThisPaymentYER, remainingOpeningBalanceYER);

                    await _allocationRepo.AddAsync(new PaymentAllocation
                    {
                        PaymentBatch = paymentBatch,
                        CashTransaction = cashIn,
                        OrderID = null,
                        PurchaseInvoiceID = null,
                        OpeningBalanceID = activeOpeningBalanceId.Value,
                        AllocatedAmount = amountForOpening,
                        AllocationDate = now,
                        Notes = "تخصيص آلي لسداد الرصيد الافتتاحي للعميل",
                        IsActive = true,
                        CreatedAt = now,
                        CreatedBy = cashierId,
                        LastModified = now,
                        UserModified = cashierId
                    });

                    remainingOpeningBalanceYER = MoneyCalculator.RoundDecimal(remainingOpeningBalanceYER - amountForOpening);
                    remainingFromThisPaymentYER = MoneyCalculator.RoundDecimal(remainingFromThisPaymentYER - amountForOpening);
                    totalAllocatedAmountYER = MoneyCalculator.RoundDecimal(totalAllocatedAmountYER + amountForOpening);
                }

                // =========================================================
                // 🌟 ج-2) ثانياً: سداد الفواتير غير المسددة (الأقدم فالأحدث FIFO أو حسب ترتيب المستخدم)
                // =========================================================
                foreach (var inv in orderedUnpaidInvoices)
                {
                    if (remainingFromThisPaymentYER <= 0m) break;

                    decimal invoiceRemainingDebtYER = remainingDebtPerOrder[inv.OrderID];
                    if (invoiceRemainingDebtYER <= 0m) continue;

                    decimal amountToAllocateYER = Math.Min(remainingFromThisPaymentYER, invoiceRemainingDebtYER);

                    await _allocationRepo.AddAsync(new PaymentAllocation
                    {
                        PaymentBatch = paymentBatch,
                        CashTransaction = cashIn,
                        OrderID = inv.OrderID,
                        AllocatedAmount = amountToAllocateYER,
                        AllocationDate = now,
                        Notes = $"تخصيص آلي لسداد الفاتورة رقم {inv.ReceiptNumber}",
                        IsActive = true,
                        CreatedAt = now,
                        CreatedBy = cashierId,
                        LastModified = now,
                        UserModified = cashierId
                    });

                    // تحديث المتبقي في الرام
                    decimal newRemainingOnInvoice = MoneyCalculator.RoundDecimal(invoiceRemainingDebtYER - amountToAllocateYER);
                    remainingDebtPerOrder[inv.OrderID] = newRemainingOnInvoice;
                    remainingFromThisPaymentYER = MoneyCalculator.RoundDecimal(remainingFromThisPaymentYER - amountToAllocateYER);
                    totalAllocatedAmountYER = MoneyCalculator.RoundDecimal(totalAllocatedAmountYER + amountToAllocateYER);

                    // تحديث حالة دفع الفاتورة الأصلية المتتبعة
                    var trackedOrder = trackedOrdersMap[inv.OrderID];
                    trackedOrder.PaymentStatusId = newRemainingOnInvoice <= 0m
                        ? PaymentStatusConsts.Paid
                        : PaymentStatusConsts.Partial;
                    trackedOrder.LastModified = now;
                    trackedOrder.UserModified = cashierId;
                }
            }

            // =========================================================
            // 🛡️ 7.5 الرقابة الختامية: يجب تخصيص كامل مبلغ سند القبض
            // =========================================================
            decimal unallocatedAmountYER = MoneyCalculator.RoundDecimal(totalReceiptAmountYER - totalAllocatedAmountYER);

            if (unallocatedAmountYER != 0m)
            {
                await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                return Result<string>.Failure(
                    $"خطأ سلامة بيانات محاسبية: تبقى مبلغ ({unallocatedAmountYER} ريال) لم يتم تخصيصه للفواتير أو الرصيد الافتتاحي!");
            }

            // 8. الاعتماد النهائي وحفظ الكل في معاملة واحدة
            await _unitOfWork.CommitTransactionAsync(cancellationToken);

            return Result<string>.Success(
                data: $"REC-{paymentBatch.PaymentBatchID}",
                statusCode: 200,
                message: $"تم قبض مبلغ ({totalReceiptAmountYER} ريال) وتخصيصه لسداد مديونية العميل بنجاح.");
        }
        catch (Exception ex)
        {
            // التراجع الكامل عن الترانزاكشن باستخدام CancellationToken.None لضمان تنفيذ التراجع حتى لو انقطع اتصال العميل
            await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);

            // 🛡️ معالجة التزامن (Race Condition): لو وصل طلبان بنفس المفتاح في نفس الملي ثانية، 
            // وأحدهما حفظ والآخر اصطدم بالـ Unique Index في الداتا بيز، نرجع رقم السند المحفوظ بسلام!
            var concurrentBatchId = await _batchRepo.GetAsync(
                predicate: b => b.IdempotencyKey == request.IdempotencyKey,
                selector: b => (int?)b.PaymentBatchID
            );

            if (concurrentBatchId.HasValue)
            {
                return Result<string>.SuccessWithNote(
                    $"REC-{concurrentBatchId.Value}",
                    true,
                    "تم تنفيذ سند القبض مسبقاً.");
            }

            return Result<string>.Failure($"حدث خطأ داخلي أثناء حفظ سند القبض: {ex.Message}");
        }
    }

 
}