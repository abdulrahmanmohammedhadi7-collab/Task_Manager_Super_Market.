using Application.Common.Models;
using Application.Exceptions;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;

namespace Application.Features.PurchaseInvoices.PurchaseReturns.Commands.CreatePurchaseReturn
{
    public class CreatePurchaseReturnCommandHandler : IRequestHandler<CreatePurchaseReturnCommand, Result<string>>
    {
        private readonly IGenericRepository<PurchaseReturn> _returnRepo;
        private readonly IGenericRepository<PurchaseReturnItem> _returnItemRepo;
        private readonly IGenericRepository<PurchaseInvoice> _invoiceRepo;
        private readonly IGenericRepository<PurchaseInvoiceDetail> _invoiceDetailRepo;
        private readonly IGenericRepository<InventoryReason> _reasonRepo;
        private readonly ILocationRepository _locationRepo;
        private readonly IGenericRepository<InventoryBalance> _inventoryBalanceRepo;
        private readonly IGenericRepository<InventoryLog> _inventoryLogRepo;
        private readonly IGenericRepository<PaymentAllocation> _allocationRepo;
        private readonly IGenericRepository<CashTransaction> _cashRepo;
        private readonly IGenericRepository<Period> _periodRepo;
        private readonly IFinancialAccountRepository _financialAccountRepo;
        private readonly IPaymentMethodCacheService _paymentMethodCache;
        private readonly ISequenceGenerator _sequenceGenerator;
        private readonly IPurchaseInventoryService _purchaseInventoryService;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;
        private readonly IUnitOfWork _unitOfWork;

        public CreatePurchaseReturnCommandHandler(
            IGenericRepository<PurchaseReturn> returnRepo,
            IGenericRepository<PurchaseReturnItem> returnItemRepo,
            IGenericRepository<PurchaseInvoice> invoiceRepo,
            IGenericRepository<PurchaseInvoiceDetail> invoiceDetailRepo,
            IGenericRepository<InventoryReason> reasonRepo,
            ILocationRepository locationRepo,
            IGenericRepository<InventoryBalance> inventoryBalanceRepo,
            IGenericRepository<InventoryLog> inventoryLogRepo,
            IGenericRepository<PaymentAllocation> allocationRepo,
            IGenericRepository<CashTransaction> cashRepo,
            IGenericRepository<Period> periodRepo,
            IFinancialAccountRepository financialAccountRepo,
            IPaymentMethodCacheService paymentMethodCache,
            ISequenceGenerator sequenceGenerator,
            IDateTimeProvider dateTime,
            ICurrentUserService user,
            IUnitOfWork unitOfWork,
            IPurchaseInventoryService purchaseInventoryService)
        {
            _returnRepo = returnRepo;
            _returnItemRepo = returnItemRepo;
            _invoiceRepo = invoiceRepo;
            _invoiceDetailRepo = invoiceDetailRepo;
            _reasonRepo = reasonRepo;
            _locationRepo = locationRepo;
            _inventoryBalanceRepo = inventoryBalanceRepo;
            _inventoryLogRepo = inventoryLogRepo;
            _allocationRepo = allocationRepo;
            _cashRepo = cashRepo;
            _periodRepo = periodRepo;
            _financialAccountRepo = financialAccountRepo;
            _paymentMethodCache = paymentMethodCache;
            _sequenceGenerator = sequenceGenerator;
            _dateTime = dateTime;
            _user = user;
            _unitOfWork = unitOfWork;
            _purchaseInventoryService = purchaseInventoryService;
        }

        public async Task<Result<string>> Handle(CreatePurchaseReturnCommand request, CancellationToken cancellationToken)
        {
            int userId = _user.UserId;
            if (userId <= 0)
                return Result<string>.Failure("بيانات المستخدم غير صالحة.", 401);

            // =========================================================
            // 🛡️ القسم 1: منع التكرار وفحص أسباب الإرجاع للمشتريات
            // =========================================================
            var existingReturnNo = await _returnRepo.GetAsync(
                predicate: r => r.IdempotencyKey == request.IdempotencyKey,
                selector: r => r.ReturnNumber);

            if (existingReturnNo != null)
                return Result<string>.SuccessWithNote(existingReturnNo, true, "تم تنفيذ مرتجع المشتريات هذا مسبقاً.");

            if (request.Items == null || request.Items.Count == 0)
                return Result<string>.Failure("يجب تحديد صنف واحد على الأقل لإرجاعه.", 400);

            if (request.PeriodId.HasValue && request.PeriodId.Value <= 0)
                return Result<string>.Failure("رقم الوردية المحدد غير صالح.", 400);

            var requestedDetailIdsCheck = request.Items.Select(i => i.DetailId).Distinct().ToList();
            if (requestedDetailIdsCheck.Count != request.Items.Count)
                return Result<string>.Failure("لا يمكن تكرار نفس سطر الفاتورة أكثر من مرة في نفس مرتجع المشتريات.", 400);

            var requestedReasonIds = request.Items.Select(i => i.ReasonTypeId).Distinct().ToList();
            var validReasons = await _reasonRepo.GetAllAsync(
                selector: r => r.ReasonTypeId,
                predicate: r => requestedReasonIds.Contains(r.ReasonTypeId) && r.IsActive && r.IsPurchaseReturnAllowed);

            if (validReasons.Count != requestedReasonIds.Count)
                return Result<string>.Failure("أحد أسباب الإرجاع المختارة غير موجود أو معطّل أو غير مخصص لمرتجعات المشتريات.", 400);

            // =========================================================
            // 🔒 القسم 2: فتح الترانزاكشن وفحص الفاتورة والمخزن والسطور
            // =========================================================
            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {

                var initialLocks = new List<string>
                {
                    LockKeys.PurchaseInvoiceDocument(request.PurchaseInvoiceId)
                };

                if (request.PeriodId.HasValue)
                    initialLocks.Add(LockKeys.Period(request.PeriodId.Value));

                await _unitOfWork.AcquireLocksAsync(initialLocks, cancellationToken);

                var originalInvoice = await _invoiceRepo.GetTrackedAsync(
                    i => i.InvoiceId == request.PurchaseInvoiceId && i.IsActive);

                if (originalInvoice == null)
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<string>.Failure("فاتورة المشتريات الأصلية غير موجودة أو ملغاة.", 404);
                }

                // 🔒 قفل المورد (03:SUPP بعد 01:PERIOD و 02:DOC) لمنع تداخل إطفاء الدين بالمرتجع مع سند سداد FIFO متزامن
                await _unitOfWork.AcquireLocksAsync(
                    new[] { LockKeys.Supplier(originalInvoice.SupplierId) },
                    cancellationToken);

                int targetLocationId = request.LocationId ?? originalInvoice.LocationId;
                if (!await _locationRepo.AnyAsync(l => l.LocationId == targetLocationId && l.IsActive))
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<string>.Failure("المخزن/الموقع المحدد لسحب البضاعة المرتجعة غير موجود أو معطّل.", 400);
                }

                var requestedDetailIds = request.Items.Select(i => i.DetailId).Distinct().ToList();

                var origDetails = await _invoiceDetailRepo.GetAllAsync(
                    selector: d => new
                    {
                        d.DetailId,
                        d.UnitId,
                        d.Quantity,
                        d.BonusQuantity,
                        d.PiecesPerUnitSnapshot,
                        d.TaxAmountOriginal,
                        d.SubTotalOriginal,
                        ProductId = d.Unit.ProductId,
                        ProductName = d.Unit.Product.Name
                    },
                    predicate: d => d.InvoiceId == originalInvoice.InvoiceId
                                 && d.IsActive
                                 && requestedDetailIds.Contains(d.DetailId));

                if (origDetails.Count != requestedDetailIds.Count)
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<string>.Failure("أحد السطور المحددة لا ينتمي لفاتورة المشتريات الأصلية أو معطّل.", 400);
                }

                var origDetailsDict = origDetails.ToDictionary(d => d.DetailId);

                // جلب المرتجعات السابقة الفعالة لسطور هذه الفاتورة
                var prevReturnItems = await _returnItemRepo.GetAllAsync(
                    selector: ri => new
                    {
                        ri.DetailId,
                        ri.QuantityReturned,
                        ri.SubTotalRefundOriginal
                    },
                    predicate: ri => requestedDetailIds.Contains(ri.DetailId)
                                  && ri.IsActive
                                  && ri.PurchaseReturn.IsActive);

                var prevReturnedDict = prevReturnItems
                    .GroupBy(x => x.DetailId)
                    .ToDictionary(
                        g => g.Key,
                        g => (
                            Qty: Math.Round(g.Sum(x => x.QuantityReturned), 3),
                            AmountOrig: MoneyCalculator.RoundDecimal(g.Sum(x => x.SubTotalRefundOriginal))
                        ));

                // =========================================================
                // 🧮 القسم 3: حساب الكميات والمبالغ (بعد البونص) وفحص المخزون والمالية
                // =========================================================
                decimal totalCreditOriginal = 0m;
                decimal totalTaxOriginal = 0m;

                var calculatedItems = new List<(
                    int DetailId,
                    int UnitId,
                    int ProductId,
                    string ProductName,
                    decimal PiecesPerUnitSnapshot,
                    decimal QtyReturned,
                    decimal BasePiecesToDeduct,
                    int ReasonTypeId,
                    decimal UnitReturnPriceOrig,
                    decimal LineRefundOrig,
                    decimal LineRefundYER
                )>();

                foreach (var reqItem in request.Items)
                {
                    var orig = origDetailsDict[reqItem.DetailId];
                    prevReturnedDict.TryGetValue(orig.DetailId, out var prevInfo);

                    decimal totalReceivedUnits = Math.Round(orig.Quantity + orig.BonusQuantity, 3);
                    decimal cumulativeReturned = Math.Round(prevInfo.Qty + reqItem.QuantityReturned, 3);

                    if (cumulativeReturned > totalReceivedUnits)
                    {
                        await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                        decimal maxAllowed = Math.Round(totalReceivedUnits - prevInfo.Qty, 3);
                        return Result<string>.Failure(
                            $"الكمية المراد إرجاعها للصنف ({orig.ProductName}) تتجاوز الكمية المتبقية في الفاتورة ({maxAllowed}).", 400);
                    }

                    // السعر الصافي للوحدة بعملة الفاتورة بعد الخصم والضريبة والبونص
                    decimal unitReturnPriceOrig = totalReceivedUnits > 0m
                        ? Math.Round(orig.SubTotalOriginal / totalReceivedUnits, 4)
                        : 0m;

                    decimal lineRefundOrig = cumulativeReturned == totalReceivedUnits
                        ? Math.Max(0m, MoneyCalculator.RoundDecimal(orig.SubTotalOriginal - prevInfo.AmountOrig))
                        : MoneyCalculator.RoundDecimal(unitReturnPriceOrig * reqItem.QuantityReturned);

                    decimal lineRefundYER = MoneyCalculator.RoundDecimal(lineRefundOrig * originalInvoice.ExchangeRate);
                    decimal lineTaxOrig = totalReceivedUnits > 0m
                        ? MoneyCalculator.RoundDecimal(orig.TaxAmountOriginal * (reqItem.QuantityReturned / totalReceivedUnits))
                        : 0m;

                    decimal basePiecesToDeduct = Math.Round(reqItem.QuantityReturned * orig.PiecesPerUnitSnapshot, 3);

                    calculatedItems.Add((
                        orig.DetailId, orig.UnitId, orig.ProductId, orig.ProductName,
                        orig.PiecesPerUnitSnapshot, reqItem.QuantityReturned, basePiecesToDeduct,
                        reqItem.ReasonTypeId, unitReturnPriceOrig, lineRefundOrig, lineRefundYER));

                    totalCreditOriginal = MoneyCalculator.RoundDecimal(totalCreditOriginal + lineRefundOrig);
                    totalTaxOriginal = MoneyCalculator.RoundDecimal(totalTaxOriginal + lineTaxOrig);
                }

                // فحص كفاية الرصيد الفعلي في المخزن المختار
                var neededPerProduct = calculatedItems
                    .GroupBy(i => i.ProductId)
                    .ToDictionary(g => g.Key, g => Math.Round(g.Sum(x => x.BasePiecesToDeduct), 3));

                var productIds = neededPerProduct.Keys.ToList();

                // 🔒 قفل أصناف المخزون والـ WAC (05:INV بعد 02:DOC -> يستحيل الـ Deadlock)
                await _unitOfWork.AcquireLocksAsync(
                    productIds.Select(LockKeys.InventoryProduct),
                    cancellationToken);

                var balances = await _inventoryBalanceRepo.GetListTrackedAsync(
                    b => b.LocationId == targetLocationId && productIds.Contains(b.ProductId));
                var balancesDict = balances.ToDictionary(b => b.ProductId);

                foreach (var kvp in neededPerProduct)
                {
                    balancesDict.TryGetValue(kvp.Key, out var bal);
                    decimal available = bal?.Quantity ?? 0m;
                    if (available < kvp.Value)
                    {
                        await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                        string prodName = calculatedItems.First(x => x.ProductId == kvp.Key).ProductName;
                        return Result<string>.Failure(
                            $"الرصيد الفعلي للصنف ({prodName}) في المخزن هو ({available} حبة) ولا يكفي لإرجاع ({kvp.Value} حبة) للمورد.", 409);
                    }
                }

                // التسوية المالية مع المورد (متطابقة 100% مع View_SupplierOutstandingInvoices)
                var prevReturns = await _returnRepo.GetAllAsync(
                    selector: r => new { r.PurchaseReturnId, r.TotalCreditAmount },
                    predicate: r => r.PurchaseInvoiceId == originalInvoice.InvoiceId && r.IsActive);

                decimal prevReturnsTotalOrig = MoneyCalculator.RoundDecimal(prevReturns.Sum(r => r.TotalCreditAmount));
                decimal netInvoiceBeforeTodayOrig = Math.Max(0m, MoneyCalculator.RoundDecimal(originalInvoice.TotalAmount - prevReturnsTotalOrig));

                if (totalCreditOriginal > netInvoiceBeforeTodayOrig)
                    totalCreditOriginal = netInvoiceBeforeTodayOrig;

                var prevAllocations = await _allocationRepo.GetAllAsync(
                    selector: a => a.AllocatedAmount,
                    predicate: a => a.PurchaseInvoiceID == originalInvoice.InvoiceId
                                 && a.IsActive
                                 && a.CashTransaction.IsActive
                                 && !a.CashTransaction.IsIncome
                                 && a.CashTransaction.CashFlowDirection == CashFlowDirections.Out
                                 && a.PaymentBatch.IsActive == true);
                decimal prevPaidOrig = MoneyCalculator.RoundDecimal(prevAllocations.Sum());

                decimal prevCashRefundsOrig = 0m;
                var prevReturnIds = prevReturns.Select(r => r.PurchaseReturnId).ToList();
                if (prevReturnIds.Count > 0)
                {
                    var prevCash = await _cashRepo.GetAllAsync(
                        selector: ct => ct.OriginalAmount,
                        predicate: ct => ct.IsActive && ct.IsIncome && ct.CashFlowDirection == CashFlowDirections.In
                                      && ct.PurchaseReturnId.HasValue && prevReturnIds.Contains(ct.PurchaseReturnId.Value));
                    prevCashRefundsOrig = MoneyCalculator.RoundDecimal(prevCash.Sum());
                }

                decimal netPaidSoFarOrig = MoneyCalculator.RoundDecimal(prevPaidOrig - prevCashRefundsOrig);
                decimal currentUnpaidDebtOrig = Math.Max(0m, MoneyCalculator.RoundDecimal(netInvoiceBeforeTodayOrig - netPaidSoFarOrig));

                decimal deductedFromDebtOrig = Math.Min(totalCreditOriginal, currentUnpaidDebtOrig);
                decimal cashRefundFromSupplierOrig = MoneyCalculator.RoundDecimal(totalCreditOriginal - deductedFromDebtOrig);

                // فحص الحساب وطريقة الدفع والوردية إذا كان هناك مبلغ نقدي سيُسترد من المورد
                if (cashRefundFromSupplierOrig > 0m)
                {
                    if (!request.CashRefundAccountId.HasValue || !request.CashRefundMethodId.HasValue)
                    {
                        await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                        return Result<string>.Failure(
                            $"قيمة المرتجع ({totalCreditOriginal}) تتجاوز الدين المتبقي للمورد ({currentUnpaidDebtOrig})؛ يرجى تحديد الحساب المالي وطريقة الاستلام لاسترداد الفرق ({cashRefundFromSupplierOrig}).", 400);
                    }

                    var refundAccount = await _financialAccountRepo.GetAsync(
                                  predicate: a => a.AccountId == request.CashRefundAccountId.Value,
                                  selector: a => new { a.IsActive, a.AccountTypeId, a.BaseCurrencyId });

                    if (refundAccount == null || !refundAccount.IsActive)
                    {
                        await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                        return Result<string>.Failure("الحساب المالي المحدد لاستلام المبلغ المسترد غير موجود أو معطّل.", 400);
                    }

                    var methodsDict = await _paymentMethodCache.GetActivePaymentMethodsAsync();
                    if (methodsDict == null || !methodsDict.TryGetValue(request.CashRefundMethodId.Value, out var methodInfo))
                    {
                        await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                        return Result<string>.Failure("طريقة الدفع المحددة غير موجودة أو معطّلة.", 400);
                    }

                    if (!FinancialRoutingHelper.IsAccountCompatibleWithMethod(request.CashRefundMethodId.Value, refundAccount.AccountTypeId))
                    {
                        await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                        return Result<string>.Failure($"الحساب المالي المختار لا يتوافق محاسبياً مع طريقة الدفع ({methodInfo.MethodName})!", 400);
                    }

                    if (methodInfo.RequiresReference == true && string.IsNullOrWhiteSpace(request.CashRefundReferenceNumber))
                    {
                        await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                        return Result<string>.Failure($"طريقة الدفع ({methodInfo.MethodName}) تتطلب رقم مرجع.", 400);
                    }

                    // حماية درج الكاشير الرئيسي (AccountId = 1) بوجود وردية مفتوحة
                    if (request.CashRefundAccountId.Value == SystemAccountConsts.MainCashAccountId)
                    {
                        if (!request.PeriodId.HasValue || request.PeriodId.Value <= 0)
                        {
                            await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                            return Result<string>.Failure("عند توريد المبلغ المسترد إلى درج الصندوق الرئيسي، يجب وجود وردية مفتوحة.", 400);
                        }

                        var periodInfo = await _periodRepo.GetAsync(
                            predicate: p => p.PeriodId == request.PeriodId.Value,
                            selector: p => new { p.IsActive, p.IsClosed, p.OpenedByUserId });

                        if (periodInfo == null || !periodInfo.IsActive || periodInfo.IsClosed || periodInfo.OpenedByUserId != userId)
                        {
                            await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                            return Result<string>.Failure("الوردية المحددة غير صالحة أو مغلقة أو تخص كاشيراً آخر.", 400);
                        }
                    }
                    else if (originalInvoice.CurrencyId != refundAccount.BaseCurrencyId)
                    {
                        await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                        return Result<string>.Failure(
                            "الحساب المالي المختار لاستلام المبلغ المسترد مخصص لعملة مختلفة عن عملة فاتورة الشراء!", 400);
                    }
                }

                // =========================================================
                // 💾 القسم 4: الحفظ، خصم المخزون، توثيق الصندوق، وتحديث الفاتورة
                // =========================================================
                DateTime now = _dateTime.Now;
                string returnNumber = await _sequenceGenerator.GetNextPurchaseReturnNumberAsync(cancellationToken);

                var purchaseReturn = new PurchaseReturn
                {
                    ReturnNumber = returnNumber,
                    IdempotencyKey = request.IdempotencyKey,
                    PurchaseInvoiceId = originalInvoice.InvoiceId,
                    SupplierId = originalInvoice.SupplierId,
                    LocationId = targetLocationId,
                    PeriodId = request.PeriodId,
                    CurrencyId = originalInvoice.CurrencyId,
                    ExchangeRate = originalInvoice.ExchangeRate,
                    TaxAmount = totalTaxOriginal,
                    ReturnDate = now,
                    TotalCreditAmount = totalCreditOriginal,
                    Notes = string.IsNullOrWhiteSpace(request.Notes)
                        ? $"مرتجع مشتريات للفاتورة رقم {originalInvoice.InvoiceNumber}"
                        : request.Notes.Trim(),
                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = userId,
                    LastModified = now,
                    UserModified = userId
                };

                foreach (var item in calculatedItems)
                {
                    purchaseReturn.PurchaseReturnItems.Add(new PurchaseReturnItem
                    {
                        DetailId = item.DetailId,
                        ReasonTypeId = item.ReasonTypeId,
                        QuantityReturned = item.QtyReturned,
                        PiecesPerUnitSnapshot = item.PiecesPerUnitSnapshot,
                        ReturnPrice = item.UnitReturnPriceOrig,
                        SubTotalRefundOriginal = item.LineRefundOrig,
                        SubTotalRefundYer = item.LineRefundYER,
                        IsActive = true,
                        CreatedAt = now,
                        CreatedBy = userId,
                        LastModified = now,
                        UserModified = userId
                    });

                    var bal = balancesDict[item.ProductId];
                    bal.Quantity = Math.Round(bal.Quantity - item.BasePiecesToDeduct, 3);
                    bal.LastModified = now;
                    bal.UserModified = userId;

                    await _inventoryLogRepo.AddAsync(new InventoryLog
                    {
                        UnitId = item.UnitId,
                        PurchaseReturn = purchaseReturn,
                        LocationId = targetLocationId,
                        ChangeQuantity = -item.BasePiecesToDeduct,
                        BalanceAfterChange = bal.Quantity,
                        ReasonTypeId = item.ReasonTypeId,
                        LogDate = now,
                        IsActive = true,
                        CreatedAt = now,
                        CreatedBy = userId,
                        LastModified = now,
                        UserModified = userId
                    });
                }

                // ✅ إعادة حساب متوسط التكلفة المرجح (WAC) بعد مرتجع المشتريات
                var costAdjustments = calculatedItems
                    .GroupBy(x => x.ProductId)
                    .ToDictionary(
                        g => g.Key,
                        g => (
                            BasePieces: Math.Round(g.Sum(x => x.BasePiecesToDeduct), 3),
                            ValueYER: g.Sum(x => x.LineRefundYER)
                        ));

                await _purchaseInventoryService.AdjustCostOnReversalAsync(costAdjustments, isAddingBack: false, userId, now);

                await _returnRepo.AddAsync(purchaseReturn);

                // تحديث حالة دفع الفاتورة الأصلية إذا أطفأ المرتجع كامل دينها
                decimal remainingDebtAfterReturn = MoneyCalculator.RoundDecimal(currentUnpaidDebtOrig - deductedFromDebtOrig);
                if (remainingDebtAfterReturn <= 0m && originalInvoice.PaymentStatusId != PaymentStatusConsts.Paid)
                {
                    originalInvoice.PaymentStatusId = PaymentStatusConsts.Paid;
                    originalInvoice.LastModified = now;
                    originalInvoice.UserModified = userId;
                }

                // تسجيل الاسترداد النقدي/البنكي من المورد (TransactionType = RECEIPT لاحترام قيد CK_TransactionType_SourceMatch!)
                if (cashRefundFromSupplierOrig > 0m)
                {
                    decimal cashRefundYER = MoneyCalculator.RoundDecimal(cashRefundFromSupplierOrig * originalInvoice.ExchangeRate);

                    await _cashRepo.AddAsync(new CashTransaction
                    {
                        PeriodId = request.PeriodId,
                        CurrencyId = originalInvoice.CurrencyId,
                        MethodId = request.CashRefundMethodId!.Value,
                        AccountId = request.CashRefundAccountId!.Value,
                        PurchaseReturn = purchaseReturn,
                        TransactionType = TransactionTypes.Receipt,
                        CashFlowDirection = CashFlowDirections.In,
                        IsIncome = true,
                        OriginalAmount = cashRefundFromSupplierOrig,
                        ExchangeRateUsed = originalInvoice.ExchangeRate,
                        AmountYer = cashRefundYER,
                        TransactionDate = now,
                        ReferenceNumber = string.IsNullOrWhiteSpace(request.CashRefundReferenceNumber) ? null : request.CashRefundReferenceNumber.Trim(),
                        Notes = $"مبلغ مسترد من المورد مقابل مرتجع مشتريات رقم {returnNumber}",
                        IsActive = true,
                        CreatedAt = now,
                        CreatedBy = userId,
                        LastModified = now,
                        UserModified = userId
                    });
                }

                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                return Result<string>.Success(returnNumber,201,$"تم حفظ مرتجع المشتريات ({returnNumber}) بنجاح. (المخصوم من الدين: {deductedFromDebtOrig}، المسترد من المورد: {cashRefundFromSupplierOrig}).");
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

                var concurrentNo = await _returnRepo.GetAsync(
                    predicate: r => r.IdempotencyKey == request.IdempotencyKey,
                    selector: r => r.ReturnNumber);

                if (concurrentNo != null)
                    return Result<string>.SuccessWithNote(concurrentNo, true, "تم تنفيذ مرتجع المشتريات هذا مسبقاً.");

                return Result<string>.Failure($"حدث خطأ داخلي أثناء حفظ مرتجع المشتريات: {ex.Message}", 500);
            }
        }
    }
}
