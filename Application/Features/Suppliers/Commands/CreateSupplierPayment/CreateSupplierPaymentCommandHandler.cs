using Application.Common.Models;
using Application.DTOs.Suppliers;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.Exceptions;
using Domain.Constants;
using Domain.Entities;
using Domain.Entities_Views;
using MediatR;

namespace Application.Features.Suppliers.Commands.CreateSupplierPayment;

public class CreateSupplierPaymentCommandHandler
    : IRequestHandler<CreateSupplierPaymentCommand, Result<SupplierPaymentResultDto>>
{
    private readonly IGenericRepository<Supplier> _supplierRepo;
    private readonly IGenericRepository<Currency> _currencyRepo;
    private readonly IGenericRepository<Period> _periodRepo;
    private readonly IGenericRepository<OpeningBalance> _openingBalanceRepo;
    private readonly IGenericRepository<PurchaseInvoice> _invoiceRepo;
    private readonly IGenericRepository<PaymentBatch> _batchRepo;
    private readonly IGenericRepository<CashTransaction> _cashRepo;
    private readonly IGenericRepository<PaymentAllocation> _allocationRepo;
    private readonly IGenericRepository<ViewSupplierOutstandingInvoice> _outstandingViewRepo;
    private readonly IFinancialAccountRepository _financialAccountRepo;
    private readonly IPaymentMethodCacheService _paymentMethodCache;
    private readonly IExchangeRateCacheService _exchangeRateCache;
    private readonly IDateTimeProvider _dateTime;
    private readonly ICurrentUserService _user;
    private readonly IUnitOfWork _unitOfWork;

    public CreateSupplierPaymentCommandHandler(
        IGenericRepository<Supplier> supplierRepo,
        IGenericRepository<Currency> currencyRepo,
        IGenericRepository<Period> periodRepo,
        IGenericRepository<OpeningBalance> openingBalanceRepo,
        IGenericRepository<PurchaseInvoice> invoiceRepo,
        IGenericRepository<PaymentBatch> batchRepo,
        IGenericRepository<CashTransaction> cashRepo,
        IGenericRepository<PaymentAllocation> allocationRepo,
        IGenericRepository<ViewSupplierOutstandingInvoice> outstandingViewRepo,
        IFinancialAccountRepository financialAccountRepo,
        IPaymentMethodCacheService paymentMethodCache,
        IExchangeRateCacheService exchangeRateCache,
        IDateTimeProvider dateTime,
        ICurrentUserService user,
        IUnitOfWork unitOfWork)
    {
        _supplierRepo = supplierRepo;
        _currencyRepo = currencyRepo;
        _periodRepo = periodRepo;
        _openingBalanceRepo = openingBalanceRepo;
        _invoiceRepo = invoiceRepo;
        _batchRepo = batchRepo;
        _cashRepo = cashRepo;
        _allocationRepo = allocationRepo;
        _outstandingViewRepo = outstandingViewRepo;
        _financialAccountRepo = financialAccountRepo;
        _paymentMethodCache = paymentMethodCache;
        _exchangeRateCache = exchangeRateCache;
        _dateTime = dateTime;
        _user = user;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<SupplierPaymentResultDto>> Handle(
        CreateSupplierPaymentCommand request, CancellationToken cancellationToken)
    {
        int userId = _user.UserId;
        if (userId <= 0)
            return Result<SupplierPaymentResultDto>.Failure("بيانات المستخدم غير صالحة.", 401);

        // =========================================================
        // 🛡️ 1. فحص عدم التكرار (Idempotency Check)
        // =========================================================
        var existingBatchId = await _batchRepo.GetAsync(
            predicate: pb => pb.IdempotencyKey == request.IdempotencyKey,
            selector: pb => (int?)pb.PaymentBatchID);

        if (existingBatchId.HasValue)
            return Result<SupplierPaymentResultDto>.Failure(
                $"تم تنفيذ عملية سداد المورد هذه مسبقاً برقم حزمة ({existingBatchId.Value}).", 409);

        // =========================================================
        // 🔍 2. فحص المورد، العملة، سعر الصرف، والوردية (إن لزم)
        // =========================================================
        var supplier = await _supplierRepo.GetAsync(
            predicate: s => s.SupplierId == request.SupplierId && s.IsActive,
            selector: s => new { s.SupplierId, s.Name });

        if (supplier == null)
            return Result<SupplierPaymentResultDto>.Failure("المورد المطلوب غير موجود أو موقوف.", 404);

        var currency = await _currencyRepo.GetAsync(
            predicate: c => c.CurrencyId == request.CurrencyId && c.IsActive,
            selector: c => new { c.CurrencyId, c.CurrencyCode, c.IsBase });

        if (currency == null)
            return Result<SupplierPaymentResultDto>.Failure("العملة المحددة غير موجودة أو معطّلة.", 400);

        decimal exchangeRate = 1m;
        if (!currency.IsBase)
        {
            if (request.ExchangeRate.HasValue)
            {
                if (request.ExchangeRate.Value <= 0m)
                    return Result<SupplierPaymentResultDto>.Failure("سعر الصرف يجب أن يكون أكبر من الصفر.", 400);

                exchangeRate = request.ExchangeRate.Value;
            }
            else
            {
                var activeRates = await _exchangeRateCache.GetActiveRatesAsync() ?? new Dictionary<int, decimal>();
                if (!activeRates.TryGetValue(request.CurrencyId, out exchangeRate) || exchangeRate <= 0m)
                    return Result<SupplierPaymentResultDto>.Failure("لا يوجد سعر صرف مفعل حالياً لهذه العملة.", 400);
            }
        }

        // الوردية إلزامية فقط عند الصرف من درج الكاشير الرئيسي (AccountId = 1)، وممنوع تمرير <= 0
        if (request.PeriodId.HasValue && request.PeriodId.Value <= 0)
            return Result<SupplierPaymentResultDto>.Failure("رقم الوردية المحدد غير صالح.", 400);

        bool hasMainDrawerPayment = request.Payments.Any(p => p.AccountId == SystemAccountConsts.MainCashAccountId);

        if (hasMainDrawerPayment && !request.PeriodId.HasValue)
            return Result<SupplierPaymentResultDto>.Failure("عند السداد من درج الصندوق الرئيسي، يجب وجود وردية مفتوحة.", 400);

        if (request.PeriodId.HasValue)
        {
            var periodInfo = await _periodRepo.GetAsync(
                predicate: p => p.PeriodId == request.PeriodId.Value,
                selector: p => new { p.IsActive, p.IsClosed, p.OpenedByUserId });

            if (periodInfo == null || !periodInfo.IsActive || periodInfo.IsClosed)
                return Result<SupplierPaymentResultDto>.Failure("الوردية المحددة غير صالحة أو مغلقة.", 400);

            if (hasMainDrawerPayment && periodInfo.OpenedByUserId != userId)
                return Result<SupplierPaymentResultDto>.Failure("لا يمكنك الصرف من درج الصندوق الرئيسي على وردية كاشير آخر.", 403);
        }

        // =========================================================
        // 💰 3. فحص طرق الدفع والأرصدة المالية وتوافق الحسابات
        // =========================================================
        var activeMethods = await _paymentMethodCache.GetActivePaymentMethodsAsync();
        if (activeMethods == null || activeMethods.Count == 0)
            return Result<SupplierPaymentResultDto>.Failure("خطأ نظام: لا توجد طرق دفع مفعلة في النظام!", 400);

        foreach (var pay in request.Payments)
        {
            if (!activeMethods.TryGetValue(pay.MethodId, out var methodInfo))
                return Result<SupplierPaymentResultDto>.Failure($"طريقة الدفع رقم ({pay.MethodId}) غير موجودة أو معطّلة.", 400);

            if (methodInfo.RequiresReference == true && string.IsNullOrWhiteSpace(pay.ReferenceNumber))
                return Result<SupplierPaymentResultDto>.Failure($"طريقة الدفع ({methodInfo.MethodName}) تتطلب إدخال رقم المرجع.", 400);
        }

        var distinctAccountIds = request.Payments.Select(p => p.AccountId).Distinct().ToList();
        var activeAccounts = await _financialAccountRepo.GetAllAsync(
            selector: a => new { a.AccountId, a.AccountTypeId, a.BaseCurrencyId },
            predicate: a => distinctAccountIds.Contains(a.AccountId) && a.IsActive);

        var activeAccountsDict = activeAccounts.ToDictionary(a => a.AccountId, a => (a.AccountTypeId, a.BaseCurrencyId));

        if (activeAccountsDict.Count != distinctAccountIds.Count)
            return Result<SupplierPaymentResultDto>.Failure("أحد الحسابات المالية المختارة غير موجود أو معطّل.", 400);

        foreach (var pay in request.Payments)
        {
            var accInfo = activeAccountsDict[pay.AccountId];
            if (!FinancialRoutingHelper.IsAccountCompatibleWithMethod(pay.MethodId, accInfo.AccountTypeId))
                return Result<SupplierPaymentResultDto>.Failure(
                    $"الحساب المالي رقم ({pay.AccountId}) لا يتوافق محاسبياً مع طريقة الدفع ({activeMethods[pay.MethodId].MethodName})!", 400);

            if (pay.AccountId != SystemAccountConsts.MainCashAccountId && request.CurrencyId != accInfo.BaseCurrencyId)
                return Result<SupplierPaymentResultDto>.Failure(
                    $"الحساب المالي رقم ({pay.AccountId}) مخصص لعملة أخرى ولا يقبل السداد بهذه العملة!", 400);
        }

        decimal totalPaymentAmount = MoneyCalculator.RoundDecimal(request.Payments.Sum(p => p.Amount));

        // =========================================================
        // 🔒 4. فتح الترانزاكشن، فحص المستحقات وتوزيع السداد (FIFO أو فواتير محددة)
        // =========================================================
        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {

            // 🔒 قفل الوردية (إن وُجدت) + المورد (حماية FIFO) + الحسابات المالية المصروف منها (حماية السحب الزائد)
            var lockKeys = distinctAccountIds
                .Select(LockKeys.FinancialAccount)
                .Append(LockKeys.Supplier(request.SupplierId))
                .ToList();

            if (request.PeriodId.HasValue)
                lockKeys.Add(LockKeys.Period(request.PeriodId.Value));

            await _unitOfWork.AcquireLocksAsync(lockKeys, cancellationToken);

            // 🛡️ إعادة فحص أن الوردية لم تُغلق في الأثناء
            if (request.PeriodId.HasValue && await _periodRepo.AnyAsync(
                p => p.PeriodId == request.PeriodId.Value && (p.IsClosed || !p.IsActive)))
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<SupplierPaymentResultDto>.Failure("الوردية المحددة غير صالحة أو مغلقة.", 400);
            }

            // ✅ فحص الأرصدة داخل القفل مع عزل درج الوردية للحساب #1
            var nonDrawerAccountIds = distinctAccountIds
                .Where(id => id != SystemAccountConsts.MainCashAccountId || !request.PeriodId.HasValue)
                .ToList();

            var accountBalancesYER = nonDrawerAccountIds.Count > 0
                ? await _financialAccountRepo.GetAccountBalancesAsync(nonDrawerAccountIds)
                : new Dictionary<int, decimal>();

            foreach (var grp in request.Payments.GroupBy(p => p.AccountId))
            {
                decimal needed;
                decimal available;
                string unitLabel;

                if (grp.Key == SystemAccountConsts.MainCashAccountId && request.PeriodId.HasValue)
                {
                    needed = grp.Sum(p => MoneyCalculator.RoundDecimal(p.Amount * exchangeRate));
                    available = await _financialAccountRepo.GetPeriodCashDrawerBalanceAsync(request.PeriodId.Value, cancellationToken);
                    unitLabel = " يمني";
                }
                else
                {
                    var accInfo = activeAccountsDict[grp.Key];
                    bool isYerAcc = accInfo.BaseCurrencyId == CurrencyConsts.YER;
                    needed = isYerAcc
                        ? grp.Sum(p => MoneyCalculator.RoundDecimal(p.Amount * exchangeRate))
                        : MoneyCalculator.RoundDecimal(grp.Sum(p => p.Amount));
                    accountBalancesYER.TryGetValue(grp.Key, out available);
                    unitLabel = isYerAcc ? " يمني" : "";
                }

                if (needed > available)
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<SupplierPaymentResultDto>.Failure(
                        $"الرصيد المتاح في الحساب رقم ({grp.Key}) وهو ({available}{unitLabel}) لا يكفي لصرف ({needed}{unitLabel}).", 400);
                }
            }

            bool hasSpecificInvoices = request.SpecificInvoiceIdsToPay != null && request.SpecificInvoiceIdsToPay.Count > 0;

            // أ) حساب الرصيد الافتتاحي المتبقي للمورد بهذه العملة (يُسدّد أولاً فقط في وضع FIFO العام)
            int? openingBalanceId = null;
            decimal remainingOpeningDebt = 0m;

            if (!hasSpecificInvoices)
            {
                var opening = await _openingBalanceRepo.GetAsync(
                    predicate: ob => ob.SupplierId == request.SupplierId && ob.CurrencyId == request.CurrencyId && ob.IsActive,
                    selector: ob => new { ob.BalanceId, ob.Amount });

                if (opening != null && opening.Amount > 0m)
                {
                    var paidOnOpening = await _allocationRepo.GetAllAsync(
                        selector: a => a.AllocatedAmount,
                        predicate: a => a.OpeningBalanceID == opening.BalanceId
                                     && a.IsActive
                                     && a.CashTransaction.IsActive
                                     && !a.CashTransaction.IsIncome
                                     && a.CashTransaction.CashFlowDirection == CashFlowDirections.Out
                                     && a.PaymentBatch.IsActive == true);

                    remainingOpeningDebt = Math.Max(0m, MoneyCalculator.RoundDecimal(opening.Amount - paidOnOpening.Sum()));
                    if (remainingOpeningDebt > 0m)
                        openingBalanceId = opening.BalanceId;
                }
            }

            // ب) جلب الفواتير غير المسددة للمورد بهذه العملة من الـ View بترتيب FIFO
            var unpaidInvoices = await _outstandingViewRepo.GetAllAsync(
                predicate: v => v.SupplierID == request.SupplierId && v.CurrencyID == request.CurrencyId,
                selector: v => new { v.InvoiceID, v.RemainingDebtAmount },
                orderBy: q => q.OrderBy(v => v.InvoiceDate).ThenBy(v => v.InvoiceID));

            var targetInvoices = unpaidInvoices.ToList();

            if (hasSpecificInvoices)
            {
                var requestedSet = request.SpecificInvoiceIdsToPay!.ToHashSet();
                targetInvoices = targetInvoices.Where(i => requestedSet.Contains(i.InvoiceID)).ToList();

                if (targetInvoices.Count != requestedSet.Count)
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<SupplierPaymentResultDto>.Failure(
                        "إحدى الفواتير المحددة للسداد غير موجودة، أو مسددة بالكامل، أو لا تتبع هذا المورد بهذه العملة.", 400);
                }
            }

            decimal totalTargetDebt = MoneyCalculator.RoundDecimal(
                remainingOpeningDebt + targetInvoices.Sum(i => i.RemainingDebtAmount));

            if (totalTargetDebt <= 0m)
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<SupplierPaymentResultDto>.Failure(
                    $"لا توجد مستحقات غير مسددة للمورد ({supplier.Name}) بعملة ({currency.CurrencyCode}).", 400);
            }

            if (totalPaymentAmount > totalTargetDebt)
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<SupplierPaymentResultDto>.Failure(
                    $"إجمالي المبلغ المدفوع ({totalPaymentAmount} {currency.CurrencyCode}) يتجاوز إجمالي المستحقات المحددة ({totalTargetDebt} {currency.CurrencyCode}).", 400);
            }

            DateTime now = _dateTime.Now;

            // 1. إنشاء حزمة السداد (PaymentBatch)
            var paymentBatch = new PaymentBatch
            {
                IdempotencyKey = request.IdempotencyKey,
                PeriodID = request.PeriodId,
                CustomerID = null,
                SupplierId = request.SupplierId,
                BatchType = BatchTypes.SupplierPayment,
                BatchDate = now,
                Notes = string.IsNullOrWhiteSpace(request.Notes)
                    ? $"سداد مستحقات المورد {supplier.Name} ({currency.CurrencyCode})"
                    : request.Notes.Trim(),
                IsActive = true,
                CreatedAt = now,
                CreatedBy = userId,
                LastModified = now,
                UserModified = userId
            };
            await _batchRepo.AddAsync(paymentBatch);

            // 2. إنشاء حركات الصرف (CashTransactions) وتجهيز مصفوفة المتبقي للتوزيع
            var txTrackers = new List<(CashTransaction Tx, decimal Remaining)>();
            decimal totalPaidYER = 0m;

            foreach (var pay in request.Payments)
            {
                decimal amountYER = MoneyCalculator.RoundDecimal(pay.Amount * exchangeRate);
                totalPaidYER = MoneyCalculator.RoundDecimal(totalPaidYER + amountYER);

                var cashTrans = new CashTransaction
                {
                    PeriodId = request.PeriodId,
                    PaymentBatch = paymentBatch,
                    CurrencyId = request.CurrencyId,
                    MethodId = pay.MethodId,
                    AccountId = pay.AccountId,
                    SupplierId = request.SupplierId,
                    TransactionType = TransactionTypes.Payment,
                    CashFlowDirection = CashFlowDirections.Out,
                    IsIncome = false,
                    OriginalAmount = pay.Amount,
                    ExchangeRateUsed = exchangeRate,
                    AmountYer = amountYER,
                    TransactionDate = now,
                    ReferenceNumber = string.IsNullOrWhiteSpace(pay.ReferenceNumber) ? null : pay.ReferenceNumber.Trim(),
                    Notes = paymentBatch.Notes,
                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = userId,
                    LastModified = now,
                    UserModified = userId
                };

                await _cashRepo.AddAsync(cashTrans);
                txTrackers.Add((cashTrans, pay.Amount));
            }

            // 3. توزيع المبالغ على الرصيد الافتتاحي أولاً ثم الفواتير (FIFO Two-Pointer Allocation)
            int txIdx = 0;
            decimal allocatedToOpening = 0m;
            decimal allocatedToInvoices = 0m;
            var invoiceAllocSums = new Dictionary<int, decimal>();

            if (openingBalanceId.HasValue && remainingOpeningDebt > 0m)
            {
                decimal needed = remainingOpeningDebt;
                while (needed > 0m && txIdx < txTrackers.Count)
                {
                    var current = txTrackers[txIdx];
                    decimal alloc = Math.Min(needed, current.Remaining);

                    if (alloc > 0m)
                    {
                        await _allocationRepo.AddAsync(new PaymentAllocation
                        {
                            CashTransaction = current.Tx,
                            PaymentBatch = paymentBatch,
                            OpeningBalanceID = openingBalanceId.Value,
                            AllocatedAmount = alloc,
                            AllocationDate = now,
                            Notes = "سداد من الرصيد الافتتاحي للمورد",
                            IsActive = true,
                            CreatedAt = now,
                            CreatedBy = userId,
                            LastModified = now,
                            UserModified = userId
                        });

                        allocatedToOpening = MoneyCalculator.RoundDecimal(allocatedToOpening + alloc);
                        needed = MoneyCalculator.RoundDecimal(needed - alloc);
                        current.Remaining = MoneyCalculator.RoundDecimal(current.Remaining - alloc);
                        txTrackers[txIdx] = current;
                    }

                    if (txTrackers[txIdx].Remaining <= 0m) txIdx++;
                }
            }

            foreach (var inv in targetInvoices)
            {
                if (txIdx >= txTrackers.Count) break;

                decimal needed = inv.RemainingDebtAmount;
                decimal allocatedForThisInvoice = 0m;

                while (needed > 0m && txIdx < txTrackers.Count)
                {
                    var current = txTrackers[txIdx];
                    decimal alloc = Math.Min(needed, current.Remaining);

                    if (alloc > 0m)
                    {
                        await _allocationRepo.AddAsync(new PaymentAllocation
                        {
                            CashTransaction = current.Tx,
                            PaymentBatch = paymentBatch,
                            PurchaseInvoiceID = inv.InvoiceID,
                            AllocatedAmount = alloc,
                            AllocationDate = now,
                            Notes = "سداد فاتورة مشتريات",
                            IsActive = true,
                            CreatedAt = now,
                            CreatedBy = userId,
                            LastModified = now,
                            UserModified = userId
                        });

                        allocatedForThisInvoice = MoneyCalculator.RoundDecimal(allocatedForThisInvoice + alloc);
                        allocatedToInvoices = MoneyCalculator.RoundDecimal(allocatedToInvoices + alloc);
                        needed = MoneyCalculator.RoundDecimal(needed - alloc);
                        current.Remaining = MoneyCalculator.RoundDecimal(current.Remaining - alloc);
                        txTrackers[txIdx] = current;
                    }

                    if (txTrackers[txIdx].Remaining <= 0m) txIdx++;
                }

                if (allocatedForThisInvoice > 0m)
                    invoiceAllocSums[inv.InvoiceID] = allocatedForThisInvoice;
            }

            // 4. تحديث حالة الدفع (PaymentStatusId) لكل فاتورة تم سدادها جزئياً أو كلياً
            if (invoiceAllocSums.Count > 0)
            {
                var affectedIds = invoiceAllocSums.Keys.ToList();
                var trackedInvoices = await _invoiceRepo.GetListTrackedAsync(i => affectedIds.Contains(i.InvoiceId));
                var debtMap = targetInvoices.ToDictionary(i => i.InvoiceID, i => i.RemainingDebtAmount);

                foreach (var invEntity in trackedInvoices)
                {
                    decimal paidNow = invoiceAllocSums[invEntity.InvoiceId];
                    decimal debtBefore = debtMap[invEntity.InvoiceId];

                    invEntity.PaymentStatusId = paidNow >= debtBefore
                        ? PaymentStatusConsts.Paid
                        : PaymentStatusConsts.Partial;
                    invEntity.LastModified = now;
                    invEntity.UserModified = userId;
                }
            }

            await _unitOfWork.CommitTransactionAsync(cancellationToken);

            var resultDto = new SupplierPaymentResultDto(
                PaymentBatchId: paymentBatch.PaymentBatchID,
                SupplierId: supplier.SupplierId,
                CurrencyId: currency.CurrencyId,
                CurrencyCode: currency.CurrencyCode,
                TotalPaidAmount: totalPaymentAmount,
                TotalPaidAmountYER: totalPaidYER,
                AllocatedToOpeningBalance: allocatedToOpening,
                AllocatedToInvoices: allocatedToInvoices,
                PaidInvoicesCount: invoiceAllocSums.Count
            );

            return Result<SupplierPaymentResultDto>.Success(
                resultDto,
                201,
                $"تم تنفيذ سداد المورد ({supplier.Name}) بمبلغ ({totalPaymentAmount} {currency.CurrencyCode}) بنجاح.");
        }
        catch (ConcurrencyConflictException ex)
        {
            try { await _unitOfWork.RollbackTransactionAsync(CancellationToken.None); } catch { }
            return Result<SupplierPaymentResultDto>.Failure(ex.Message, 409);
        }
        catch (Exception ex)
        {
            try
            {
                await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            }
            catch
            {
                // تجاهل خطأ التراجع لاستكمال فحص التزامن أو إظهار الخطأ الأصلي
            }

            // 🛡️ تعافي Idempotency عند وصول طلبين متزامنين بنفس المفتاح!
            var concurrentBatchId = await _batchRepo.GetAsync(
                predicate: pb => pb.IdempotencyKey == request.IdempotencyKey,
                selector: pb => (int?)pb.PaymentBatchID);

            if (concurrentBatchId.HasValue)
                return Result<SupplierPaymentResultDto>.Failure(
                    $"تم تنفيذ عملية سداد المورد هذه مسبقاً برقم حزمة ({concurrentBatchId.Value}).", 409);

            return Result<SupplierPaymentResultDto>.Failure($"حدث خطأ داخلي أثناء تنفيذ سداد المورد: {ex.Message}", 500);
        }
    }
}