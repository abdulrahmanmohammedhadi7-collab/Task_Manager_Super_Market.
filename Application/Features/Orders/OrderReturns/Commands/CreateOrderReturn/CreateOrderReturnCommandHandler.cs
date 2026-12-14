using Application.Common.Models;
using Application.Exceptions;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;
using System;


namespace Application.Features.Orders.OrderReturns.Commands.CreateOrderReturn;

public class CreateOrderReturnCommandHandler : IRequestHandler<CreateOrderReturnCommand, Result<string>>
{
    private readonly IGenericRepository<OrderReturn> _orderReturnRepo;
    private readonly IGenericRepository<OrderReturnItem> _orderReturnItemRepo;
    private readonly IGenericRepository<Order> _orderRepo;
    private readonly IGenericRepository<OrderDetail> _orderDetailRepo;
    private readonly IGenericRepository<InventoryBalance> _inventoryBalanceRepo;
    private readonly IGenericRepository<InventoryLog> _inventoryLogRepo;
    private readonly IGenericRepository<InventoryReason> _reasonRepo;
    private readonly IGenericRepository<PaymentAllocation> _allocationRepo;
    private readonly IGenericRepository<CashTransaction> _cashTransRepo;
    private readonly IGenericRepository<Period> _periodRepo;
    private readonly IFinancialAccountRepository _financialAccountRepo;
    private readonly ISequenceGenerator _sequenceGenerator;
    private readonly ICurrentUserService _currentUser;
    private readonly  IDateTimeProvider _dateTime;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ISettingsCacheService _settingsCache;

    public CreateOrderReturnCommandHandler(
        IGenericRepository<OrderReturn> orderReturnRepo,
        IGenericRepository<OrderReturnItem> orderReturnItemRepo,
        IGenericRepository<Order> orderRepo,
        IGenericRepository<OrderDetail> orderDetailRepo,
        IGenericRepository<InventoryBalance> inventoryBalanceRepo,
        IGenericRepository<InventoryLog> inventoryLogRepo,
        IGenericRepository<InventoryReason> reasonRepo,
        IGenericRepository<PaymentAllocation> allocationRepo,
        IGenericRepository<CashTransaction> cashTransRepo,
        IGenericRepository<Period> periodRepo,
        IFinancialAccountRepository financialAccountRepo,
        ISequenceGenerator sequenceGenerator,
        ICurrentUserService currentUser,
        IUnitOfWork unitOfWork,
        ISettingsCacheService settingsCache,
        IDateTimeProvider dateTime)
    {
        _orderReturnRepo = orderReturnRepo;
        _orderReturnItemRepo = orderReturnItemRepo;
        _orderRepo = orderRepo;
        _orderDetailRepo = orderDetailRepo;
        _inventoryBalanceRepo = inventoryBalanceRepo;
        _inventoryLogRepo = inventoryLogRepo;
        _reasonRepo = reasonRepo;
        _allocationRepo = allocationRepo;
        _cashTransRepo = cashTransRepo;
        _periodRepo = periodRepo;
        _financialAccountRepo = financialAccountRepo;
        _sequenceGenerator = sequenceGenerator;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _settingsCache = settingsCache;
        _dateTime = dateTime;
    }

    public async Task<Result<string>> Handle(CreateOrderReturnCommand request, CancellationToken cancellationToken)
    {
        // استخراج رقم الكاشير الحالي من التوكن
        int cashierId = _currentUser.UserId;
        if (cashierId <= 0)
            return Result<string>.Failure("بيانات المستخدم غير صالحة.", 401);

        // =========================================================
        // 🛡️ 0. الحماية من الضغطة المزدوجة (Idempotency Check)
        // =========================================================
        var existingReturnNumber = await _orderReturnRepo.GetAsync(
            predicate: r => r.IdempotencyKey == request.IdempotencyKey,
            selector: r => r.ReturnNumber
        );

        if (existingReturnNumber != null)
        {
            return Result<string>.SuccessWithNote(
                existingReturnNumber,
                true,
                "تم تنفيذ مرتجع المبيعات هذا مسبقاً.");
        }

        // =========================================================
        // 🕵️‍♂️ القسم 1: التحقق من صلاحية أسباب الإرجاع (InventoryReasons)
        // =========================================================

        if (request.Items == null || request.Items.Count == 0)
            return Result<string>.Failure("يجب تحديد صنف واحد على الأقل لإرجاعه.");


        // 🛡️ حارس برمجي: منع تكرار نفس سطر الفاتورة (OrderDetailId) في نفس طلب المرتجع
        var requestedDetailIds = request.Items.Select(i => i.OrderDetailId).Distinct().ToList();
        if (requestedDetailIds.Count != request.Items.Count)
        {
            return Result<string>.Failure("لا يمكن تكرار نفس سطر الفاتورة أكثر من مرة في نفس طلب المرتجع.");
        }

        // التحقق من أن جميع أسباب الإرجاع مفعلة ومسموح باستخدامها في مرتجعات المبيعات (IsSalesReturnAllowed)
        var requestedReasonIds = request.Items.Select(i => i.ReasonTypeId).Distinct().ToList();
        var validReasons = await _reasonRepo.GetAllAsync(
            predicate: r => requestedReasonIds.Contains(r.ReasonTypeId)
                         && r.IsActive
                         && r.IsSalesReturnAllowed, // 👈 فحص صريح ومباشر!
            selector: r => r.ReasonTypeId
        );

        if (validReasons.Count != requestedReasonIds.Count)
        {
            return Result<string>.Failure("أحد أسباب الإرجاع المختارة غير موجود، أو معطل، أو غير مخصص لمرتجعات المبيعات!");
        }


        // =========================================================
        // 🔒 القسم 2: فتح الترانزاكشن وفحص الوردية والفرع والفاتورة والأصناف
        // =========================================================
        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {

            // 🔒 قفل الوردية والفاتورة الأصلية بترتيب هرمي موحّد (01:PERIOD ثم 02:DOC)
            await _unitOfWork.AcquireLocksAsync(
                new[]
                {
                    LockKeys.Period(request.PeriodId),
                    LockKeys.OrderDocument(request.OriginalOrderId)
                },
                cancellationToken);


            // 1. فحص الوردية الحالية للكاشير وجلب رقم الفرع/المعرض (LocationId) المرتبط بجهاز الكاشير
            var currentPeriodInfo = await _periodRepo.GetAsync(
                predicate: p => p.PeriodId == request.PeriodId,
                selector: p => new
                {
                    p.IsClosed,
                    p.IsActive,
                    p.OpenedByUserId,
                    p.Register.LocationId
                }
            );

            // إذا كانت الوردية غير موجودة أو مغلقة أو معطلة -> نتراجع ونرفض العملية
            if (currentPeriodInfo == null || currentPeriodInfo.IsClosed || !currentPeriodInfo.IsActive)
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<string>.Failure("عفواً، وردية العمل الحالية غير صالحة أو تم إغلاقها.");
            }

            // التأكد أن الوردية مفتوحة باسم الكاشير الحالي نفسه
            if (currentPeriodInfo.OpenedByUserId != cashierId)
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<string>.Failure("عفواً، لا يمكنك عمل مرتجع على وردية تخص كاشيراً آخر!");
            }

            // 2. جلب الفاتورة الأصلية بنمط Tracked (لأننا قد نحدث حالتها PaymentStatusId إذا أطفأ المرتجع دينها)
            var originalOrder = await _orderRepo.GetTrackedAsync(
                o => o.OrderId == request.OriginalOrderId && o.IsActive
            );

            if (originalOrder == null)
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<string>.Failure("فاتورة المبيعات الأصلية غير موجودة أو ملغاة.");
            }

            // 🔒 قفل العميل (03:CUST بعد 01:PERIOD و 02:DOC) لمنع تداخل إطفاء الدين بالمرتجع مع سند قبض FIFO متزامن
            if (originalOrder.CustomerId.HasValue)
            {
                await _unitOfWork.AcquireLocksAsync(
                    new[] { LockKeys.Customer(originalOrder.CustomerId.Value) },
                    cancellationToken);
            }


            // 🌟 فحص مدة المرتجع المسموحة من جدول الإعدادات (Settings Cache)
            int maxReturnDays = await _settingsCache.GetIntAsync(SettingKeys.MaxReturnDays, 7, cancellationToken);
            if (maxReturnDays > 0)
            {
                // ملاحظة: استخدمنا DateTime.Now لأنك استخدمت DateTime.Now في حفظ ReturnDate بالأسفل
                if ((_dateTime.Now - originalOrder.OrderDate).TotalDays > maxReturnDays)
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<string>.Failure(
                        $"عفواً، تجاوزت الفاتورة المدة المسموحة للاسترجاع ({maxReturnDays} أيام) من تاريخ الشراء.");
                }
            }
            // 3. التحقق من أن الفاتورة الأصلية صدرت من نفس الفرع/المعرض (LocationId) للوردية الحالية (حتى لو اختلف الكاشير!)
            var originalOrderLocationId = await _periodRepo.GetAsync(
                predicate: p => p.PeriodId == originalOrder.PeriodId,
                selector: p => p.Register.LocationId
            );

            if (originalOrderLocationId != currentPeriodInfo.LocationId)
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<string>.Failure("عفواً، لا يمكن إرجاع فاتورة مبيعات إلا في نفس الفرع/المعرض الذي صدرت منه الفاتورة الأصلية!");
            }

            // 4. جلب كل سطور الفاتورة الأصلية الفعالة مع اللقطات التاريخية (PiecesPerUnitSnapshot و IsReturnableSnapshot) باستعلام واحد!
            // (جلبنا كل سطور الفاتورة لنفحص السطور المطلوبة، ولنعرف هل اكتمل إرجاع الفاتورة كلها 100% أم لا!)
            var allOriginalOrderDetails = await _orderDetailRepo.GetAllAsync(
                predicate: d => d.OrderId == request.OriginalOrderId && d.IsActive,
                selector: d => new
                {
                    d.OrderDetailId,
                    d.UnitId,
                    d.Quantity,
                    d.SubTotalBaseYer,
                    d.PiecesPerUnitSnapshot,  // 👈 معامل التحويل التاريخي المحفوظ وقت البيع
                    d.IsReturnableSnapshot,   // 👈 سياسة الإرجاع التاريخية المحفوظة وقت البيع
                    d.Unit.ProductId,
                    ProductName = d.Unit.Product.Name
                }
            );

            // تصفية السطور التي طلب الكاشير إرجاعها اليوم فقط
            var originalDetailsList = allOriginalOrderDetails
                .Where(d => requestedDetailIds.Contains(d.OrderDetailId))
                .ToList();

            // التأكد أن جميع السطور المرسلة في طلب المرتجع تنتمي فعلياً لهذه الفاتورة الأصلية
            if (originalDetailsList.Count != requestedDetailIds.Count)
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<string>.Failure("أحد الأصناف المحددة للإرجاع لا ينتمي للفاتورة الأصلية أو غير صالح.");
            }

            // التأكد أن جميع الأصناف المراد إرجاعها كانت قابلة للإرجاع وقت بيعها (IsReturnableSnapshot == true)
            var nonReturnableItem = originalDetailsList.FirstOrDefault(d => !d.IsReturnableSnapshot);
            if (nonReturnableItem != null)
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<string>.Failure($"عفواً، الصنف ({nonReturnableItem.ProductName}) تم بيعه كصنف غير قابل للاسترجاع!");
            }

            // تحويل السطور المطلوبة إلى قاموس سريع للوصول إليها داخل الحلقة
            var originalDetailsDict = originalDetailsList.ToDictionary(d => d.OrderDetailId);

            // 5. جلب جميع الكميات والمبالغ المرتجعة سابقاً لكل سطور هذه الفاتورة (الفعالة في السطر وفي رأس المرتجع!)
            var allPreviousReturnItemsOnOrder = await _orderReturnItemRepo.GetAllAsync(
                predicate: ori => ori.OrderDetail.OrderId == request.OriginalOrderId
                               && ori.IsActive
                               && ori.Return.IsActive, // 👈 حماية: نتأكد أن إيصال المرتجع السابق نفسه فعال ولم يُلغَ!
                selector: ori => new
                {
                    ori.OrderDetailId,
                    ori.QuantityReturned,
                    ori.SubTotalRefundYer // 👈 نجلب المبلغ المسترد سابقاً للسطر لمنع ضياع هللات التقريب في الدفعة الأخيرة
                }
            );

            // تجميع ما تم إرجاعه سابقاً لكل سطر (كميةً ومبلغاً) في قاموس سريع
            var previouslyReturnedPerDetail = allPreviousReturnItemsOnOrder
                .GroupBy(x => x.OrderDetailId)
                .ToDictionary(
                    g => g.Key,
                    g => (
                        Qty: Math.Round(g.Sum(x => x.QuantityReturned), 3),
                        AmountYER: MoneyCalculator.RoundDecimal(g.Sum(x => x.SubTotalRefundYer))
                    )
                );


            // =========================================================
            // 🧮 القسم 3: حساب مبالغ الاسترداد، جبر الكسور، وفحص الصندوق الرئيسي
            // =========================================================
            decimal rawTotalRefundYER = 0;

            var calculatedReturnItems = new List<(
                int OrderDetailId,
                int UnitId,
                int ProductId,
                decimal PiecesPerUnitSnapshot,
                decimal QtyReturned,
                decimal DamagedQty,
                decimal GoodQtyToRestock,
                int ReasonTypeId,
                decimal UnitReturnPriceYER,
                decimal LineSubTotalRefundYER
            )>();

            foreach (var reqItem in request.Items)
            {
                var origDetail = originalDetailsDict[reqItem.OrderDetailId];
                previouslyReturnedPerDetail.TryGetValue(origDetail.OrderDetailId, out var prevReturnInfo);

                decimal cumulativeReturnedQty = Math.Round(prevReturnInfo.Qty + reqItem.QuantityReturned, 3);
                if (cumulativeReturnedQty > origDetail.Quantity)
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    decimal maxAllowed = Math.Round(origDetail.Quantity - prevReturnInfo.Qty, 3);
                    return Result<string>.Failure(
                        $"الكمية المراد إرجاعها للصنف ({origDetail.ProductName}) وهي ({reqItem.QuantityReturned}) تتجاوز الكمية المتبقية القابلة للإرجاع في الفاتورة ({maxAllowed})!");
                }

                decimal unitReturnPriceYER = MoneyCalculator.RoundDecimal(origDetail.SubTotalBaseYer / origDetail.Quantity);
                decimal lineRefundYER = MoneyCalculator.RoundDecimal(unitReturnPriceYER * reqItem.QuantityReturned);

                if (cumulativeReturnedQty == origDetail.Quantity)
                {
                    lineRefundYER = Math.Max(0m, MoneyCalculator.RoundDecimal(origDetail.SubTotalBaseYer - prevReturnInfo.AmountYER));
                }

                decimal goodQtyToRestock = Math.Round(reqItem.QuantityReturned - reqItem.DamagedQuantity, 3);

                calculatedReturnItems.Add((
                    origDetail.OrderDetailId,
                    origDetail.UnitId,
                    origDetail.ProductId,
                    origDetail.PiecesPerUnitSnapshot,
                    QtyReturned: reqItem.QuantityReturned,
                    DamagedQty: reqItem.DamagedQuantity,
                    GoodQtyToRestock: goodQtyToRestock,
                    reqItem.ReasonTypeId,
                    UnitReturnPriceYER: unitReturnPriceYER,
                    LineSubTotalRefundYER: lineRefundYER
                ));

                rawTotalRefundYER = MoneyCalculator.RoundDecimal(rawTotalRefundYER + lineRefundYER);
            }

            // =========================================================
            // 💰 المعادلة المحاسبية: جبر الكسور، إطفاء دين الفاتورة، والرد النقدي
            // =========================================================
            var prevOrderReturns = await _orderReturnRepo.GetAllAsync(
                predicate: r => r.OrderId == request.OriginalOrderId && r.IsActive,
                selector: r => new { r.ReturnId, r.TotalRefundAmount }
            );
            decimal previousReturnsTotalYER = MoneyCalculator.RoundDecimal(prevOrderReturns.Sum(r => r.TotalRefundAmount));

            decimal netOrderBillBeforeTodayYER = MoneyCalculator.RoundDecimal(originalOrder.TotalAmountYer - previousReturnsTotalYER);
            if (netOrderBillBeforeTodayYER <= 0)
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<string>.Failure("هذه الفاتورة تم استرداد كامل قيمتها المالية مسبقاً!");
            }

            decimal totalOriginalOrderQty = Math.Round(allOriginalOrderDetails.Sum(d => d.Quantity), 3);
            decimal totalPreviouslyReturnedOrderQty = Math.Round(allPreviousReturnItemsOnOrder.Sum(r => r.QuantityReturned), 3);
            decimal totalReturnedTodayQty = Math.Round(request.Items.Sum(i => i.QuantityReturned), 3);

            bool isEntireOrderNowReturned = totalPreviouslyReturnedOrderQty + totalReturnedTodayQty >= totalOriginalOrderQty;

            decimal finalTotalRefundAmountYER;
            if (isEntireOrderNowReturned)
            {
                finalTotalRefundAmountYER = netOrderBillBeforeTodayYER;
            }
            else
            {
                // 🌟 ربط الجبر لأقرب 100 ريال بإعدادات النظام (Settings Cache)
                bool enableRounding100 = await _settingsCache.GetBoolAsync(SettingKeys.EnableRounding100, true, cancellationToken);
                decimal candidateRefundYER = rawTotalRefundYER;

                if (enableRounding100)
                {
                    var (roundedRefundYER, _) = MoneyCalculator.RoundToNearestDenomination(rawTotalRefundYER);
                    candidateRefundYER = roundedRefundYER;
                }

                finalTotalRefundAmountYER = Math.Min(candidateRefundYER, netOrderBillBeforeTodayYER);
            }

            decimal roundingAdjustmentYER = MoneyCalculator.RoundDecimal(finalTotalRefundAmountYER - rawTotalRefundYER);

            // 🌟 تطابق 100% مع View_CustomerOutstandingInvoices (فحص الدخل والاتجاه والنوع)
            var prevOrderAllocations = await _allocationRepo.GetAllAsync(
                predicate: a => a.OrderID == request.OriginalOrderId
                             && a.IsActive
                             && a.CashTransaction.IsActive
                             && a.CashTransaction.IsIncome
                             && a.CashTransaction.CashFlowDirection == CashFlowDirections.In
                             && (a.CashTransaction.TransactionType == TransactionTypes.Receipt
                                 || a.CashTransaction.TransactionType == TransactionTypes.Sale)
                             && a.PaymentBatch.IsActive == true,
                selector: a => a.AllocatedAmount
            );
            decimal previouslyPaidOnOrderYER = MoneyCalculator.RoundDecimal(prevOrderAllocations.Sum());

            var prevReturnIds = prevOrderReturns.Select(r => r.ReturnId).ToList();
            decimal previousCashRefundsOnOrderYER = 0;
            if (prevReturnIds.Any())
            {
                var prevCashRefunds = await _cashTransRepo.GetAllAsync(
                    predicate: ct => ct.IsActive
                                  && !ct.IsIncome
                                  && ct.TransactionType == TransactionTypes.Refund
                                  && ct.CashFlowDirection == CashFlowDirections.Out
                                  && ct.OrderReturnId.HasValue
                                  && prevReturnIds.Contains(ct.OrderReturnId.Value),
                    selector: ct => ct.AmountYer
                );
                previousCashRefundsOnOrderYER = MoneyCalculator.RoundDecimal(prevCashRefunds.Sum());
            }

            decimal netCustomerPaidSoFarYER = MoneyCalculator.RoundDecimal(previouslyPaidOnOrderYER - previousCashRefundsOnOrderYER);
            decimal currentUnpaidDebtOnOrderYER = Math.Max(0m, MoneyCalculator.RoundDecimal(netOrderBillBeforeTodayYER - netCustomerPaidSoFarYER));

            decimal amountDeductedFromOrderDebtYER = Math.Min(finalTotalRefundAmountYER, currentUnpaidDebtOnOrderYER);
            decimal cashToRefundCustomerYER = MoneyCalculator.RoundDecimal(finalTotalRefundAmountYER - amountDeductedFromOrderDebtYER);

            int refundStatusId;

            if (cashToRefundCustomerYER == finalTotalRefundAmountYER && finalTotalRefundAmountYER > 0)
                refundStatusId = PaymentStatusConsts.Paid;

            else if (cashToRefundCustomerYER == 0)
                refundStatusId = PaymentStatusConsts.Credit;

            else
                refundStatusId = PaymentStatusConsts.Partial;

            if (cashToRefundCustomerYER > 0)
            {
                var mainCashAccount = await _financialAccountRepo.GetAsync(
                    predicate: a => a.AccountId == SystemAccountConsts.MainCashAccountId,
                    selector: a => new { a.IsActive, a.AccountTypeId }
                );

                if (mainCashAccount == null || !mainCashAccount.IsActive || mainCashAccount.AccountTypeId != AccountTypeConsts.Cash)
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<string>.Failure("خطأ نظام: الصندوق النقدي الرئيسي غير موجود أو معطل!");
                }

                decimal availableCashInDrawerYER = await _financialAccountRepo.GetPeriodCashDrawerBalanceAsync(
                     request.PeriodId, cancellationToken);

                if (cashToRefundCustomerYER > availableCashInDrawerYER)
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<string>.Failure(
                        $"عفواً، رصيد درج الوردية الحالية المتاح ({availableCashInDrawerYER} ريال) لا يكفي لرد المبلغ النقدي للعميل ({cashToRefundCustomerYER} ريال)!");
                }
            }

            // =========================================================
            // 💾 القسم 4: حفظ المرتجع، إرجاع المخزون السليم، وصرف النقدية
            // =========================================================
            DateTime now = _dateTime.Now;
            string returnReceiptNumber = await _sequenceGenerator.GetNextReturnReceiptNumberAsync(cancellationToken);

            // 1. إنشاء رأس فاتورة المرتجع (OrderReturn)
            var orderReturn = new OrderReturn
            {
                ReturnNumber = returnReceiptNumber,
                IdempotencyKey = request.IdempotencyKey,
                OrderId = request.OriginalOrderId,
                PeriodId = request.PeriodId,
                ReturnDate = now,
                TotalRefundAmount = finalTotalRefundAmountYER,
                RefundStatusId = refundStatusId,
                RoundingAdjustmentYer = roundingAdjustmentYER,
                Notes = string.IsNullOrWhiteSpace(request.Notes) ? $"مرتجع مبيعات للفاتورة رقم {originalOrder.ReceiptNumber}" : request.Notes,
                IsActive = true,
                CreatedAt = now,
                CreatedBy = cashierId,
                LastModified = now,
                UserModified = cashierId
            };

            // 2. جلب أرصدة المخزون في الفرع الحالي (LocationId) للأصناف التي تحتوي على كميات سليمة بنمط Tracked
            var distinctProductIdsToRestock = calculatedReturnItems
                .Where(x => x.GoodQtyToRestock > 0)
                .Select(x => x.ProductId)
                .Distinct()
                .ToList();

            var balancesDict = new Dictionary<int, InventoryBalance>();

            if (distinctProductIdsToRestock.Any())
            {
                // 🔒 قفل أصناف المخزون السليمة العائدة للمعرض (05:INV بعد 02:DOC -> يستحيل الـ Deadlock)
                await _unitOfWork.AcquireLocksAsync(
                    distinctProductIdsToRestock.Select(LockKeys.InventoryProduct),
                    cancellationToken);

                var existingBalancesList = await _inventoryBalanceRepo.GetListTrackedAsync(
                    b => b.LocationId == currentPeriodInfo.LocationId && distinctProductIdsToRestock.Contains(b.ProductId)
                );
                balancesDict = existingBalancesList.ToDictionary(b => b.ProductId);
            }

            // 3. بناء سطور المرتجع (OrderReturnItems) وإعادة الكميات السليمة فقط لرف المعرض
            foreach (var item in calculatedReturnItems)
            {
                // أ) إضافة سطر تفاصيل المرتجع (يحفظ الكمية المرتجعة الكلية والكمية التالفة منها بدقة)
                orderReturn.OrderReturnItems.Add(new OrderReturnItem
                {
                    OrderDetailId = item.OrderDetailId,
                    ReasonTypeId = item.ReasonTypeId,
                    QuantityReturned = item.QtyReturned,
                    DamagedQuantity = item.DamagedQty, // 👈 توثيق التالف داخل سطر المرتجع نفسه
                    ReturnPrice = item.UnitReturnPriceYER,
                    SubTotalRefundYer = item.LineSubTotalRefundYER,
                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = cashierId,
                    LastModified = now,
                    UserModified = cashierId
                });

                // ب) إذا كان هناك كمية سليمة صالحة للبيع (GoodQtyToRestock > 0)، نعيدها لرف المعرض ونوثقها في InventoryLogs!
                if (item.GoodQtyToRestock > 0)
                {
                    // 🌟 نضرب الكمية السليمة في لقطة معامل التحويل التاريخي (PiecesPerUnitSnapshot) وقت البيع!
                    decimal baseGoodQtyToAdd = Math.Round(item.GoodQtyToRestock * item.PiecesPerUnitSnapshot, 3);

                    if (balancesDict.TryGetValue(item.ProductId, out var balance))
                    {
                        // زيادة الرصيد الصالح للبيع في المعرض (+)
                        balance.Quantity = Math.Round(balance.Quantity + baseGoodQtyToAdd, 3);
                        balance.LastModified = now;
                        balance.UserModified = cashierId;
                    }
                    else
                    {
                        balance = new InventoryBalance
                        {
                            LocationId = currentPeriodInfo.LocationId,
                            ProductId = item.ProductId,
                            Quantity = baseGoodQtyToAdd,
                            CreatedAt = now,
                            CreatedBy = cashierId,
                            LastModified = now,
                            UserModified = cashierId
                        };
                        await _inventoryBalanceRepo.AddAsync(balance);
                        balancesDict[item.ProductId] = balance;
                    }

                    // تسجيل حركة دخول البضاعة السليمة في الصندوق الأسود للمخزون (InventoryLogs)
                    var invLog = new InventoryLog
                    {
                        UnitId = item.UnitId,
                        LocationId = currentPeriodInfo.LocationId,
                        Return = orderReturn,                 // ربط مباشر بإيصال المرتجع
                        ChangeQuantity = baseGoodQtyToAdd,    // بالموجب (+) لأنها عائدة للمخزن
                        BalanceAfterChange = balance.Quantity,
                        ReasonTypeId = item.ReasonTypeId,
                        LogDate = now,
                        IsActive = true,
                        CreatedAt = now,
                        CreatedBy = cashierId,
                        LastModified = now,
                        UserModified = cashierId
                    };

                    await _inventoryLogRepo.AddAsync(invLog);
                }
            }

            await _orderReturnRepo.AddAsync(orderReturn);

            // 4. تحديث حالة الدفع للفاتورة الأصلية (إذا أطفأ المرتجعُ الدينَ المتبقي عليها بالكامل تتحول إلى Paid!)
            decimal remainingDebtAfterThisReturn = MoneyCalculator.RoundDecimal(currentUnpaidDebtOnOrderYER - amountDeductedFromOrderDebtYER);
            if (remainingDebtAfterThisReturn <= 0 && originalOrder.PaymentStatusId != PaymentStatusConsts.Paid)
            {
                originalOrder.PaymentStatusId = PaymentStatusConsts.Paid;
                originalOrder.LastModified = now;
                originalOrder.UserModified = cashierId;
            }

            // 5. إذا كان للعميل مبلغ نقدي واجب الرد (cashToRefundCustomerYER > 0)، نصرفه من الصندوق الرئيسي (1)
            if (cashToRefundCustomerYER > 0)
            {
                var cashRefundOut = new CashTransaction
                {
                    PeriodId = request.PeriodId,
                    CurrencyId = CurrencyConsts.YER,
                    OriginalAmount = cashToRefundCustomerYER,
                    ExchangeRateUsed = 1m,
                    AmountYer = cashToRefundCustomerYER,
                    MethodId = PaymentMethodConsts.Cash,                      // 1 = كاش دائماً
                    AccountId = SystemAccountConsts.MainCashAccountId,        // 1 = الصندوق الرئيسي دائماً
                    OrderReturn = orderReturn,                                // ربط مباشر بإيصال المرتجع (يحترم CK_OnlyOneOrZeroSource)
                    TransactionType = TransactionTypes.Refund,                // "REFUND"
                    CashFlowDirection = CashFlowDirections.Out,               // "OUT"
                    IsIncome = false,                                         // خروج مال من الصندوق
                    TransactionDate = now,
                    ReferenceNumber = null,
                    Notes = $"رد نقدي من الصندوق الرئيسي لمرتجع المبيعات رقم {returnReceiptNumber} (الفاتورة {originalOrder.ReceiptNumber})",
                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = cashierId,
                    LastModified = now,
                    UserModified = cashierId
                };

                await _cashTransRepo.AddAsync(cashRefundOut);
            }

            // 6. الاعتماد النهائي وحفظ كل التغييرات بضربة واحدة!
            await _unitOfWork.CommitTransactionAsync(cancellationToken);

            return Result<string>.Success(data: returnReceiptNumber,statusCode: 201,message: $"تم حفظ مرتجع المبيعات ({returnReceiptNumber}) بنجاح. (المخصوم من الدين: {amountDeductedFromOrderDebtYER} ريال، المسترد نقداً من الصندوق: {cashToRefundCustomerYER} ريال)."
            );
        }

        catch (ConcurrencyConflictException ex)
        {
            try { await _unitOfWork.RollbackTransactionAsync(CancellationToken.None); } catch { }
            return Result<string>.Failure(ex.Message, 409);
        }

        catch (Exception ex)
        {
            try
            {
                await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            }
            catch
            {
                // تجاهل فشل Rollback حتى نستمر في فحص التزامن وإرجاع الخطأ الصحيح
            }

            var concurrentReturnNo = await _orderReturnRepo.GetAsync(
                predicate: r => r.IdempotencyKey == request.IdempotencyKey,
                selector: r => r.ReturnNumber
            );

            if (concurrentReturnNo != null)
            {
                return Result<string>.SuccessWithNote(concurrentReturnNo, true, "تم تنفيذ مرتجع المبيعات هذا مسبقاً.");
            }

            return Result<string>.Failure($"حدث خطأ داخلي أثناء حفظ مرتجع المبيعات: {ex.Message}", 500);
        }
    }
}