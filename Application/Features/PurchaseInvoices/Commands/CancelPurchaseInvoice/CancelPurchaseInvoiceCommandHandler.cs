using Application.Common.Models;
using Application.Exceptions;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;

namespace Application.Features.PurchaseInvoices.Commands.CancelPurchaseInvoice
{
    public class CancelPurchaseInvoiceCommandHandler : IRequestHandler<CancelPurchaseInvoiceCommand, Result<bool>>
    {
        private readonly IGenericRepository<PurchaseInvoice> _invoiceRepo;
        private readonly IGenericRepository<PurchaseInvoiceDetail> _detailRepo;
        private readonly IGenericRepository<PurchaseReturn> _returnRepo;
        private readonly IGenericRepository<PaymentAllocation> _allocationRepo;
        private readonly IGenericRepository<CashTransaction> _cashRepo;
        private readonly IGenericRepository<PaymentBatch> _batchRepo;
        private readonly IGenericRepository<ProductUnit> _unitRepo;
        private readonly IGenericRepository<InventoryBalance> _inventoryBalanceRepo;
        private readonly IGenericRepository<InventoryLog> _inventoryLogRepo;
        private readonly IPurchaseInventoryService _purchaseInventoryService;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;
        private readonly IUnitOfWork _unitOfWork;

        public CancelPurchaseInvoiceCommandHandler(
            IGenericRepository<PurchaseInvoice> invoiceRepo,
            IGenericRepository<PurchaseInvoiceDetail> detailRepo,
            IGenericRepository<PurchaseReturn> returnRepo,
            IGenericRepository<PaymentAllocation> allocationRepo,
            IGenericRepository<CashTransaction> cashRepo,
            IGenericRepository<PaymentBatch> batchRepo,
            IGenericRepository<ProductUnit> unitRepo,
            IGenericRepository<InventoryBalance> inventoryBalanceRepo,
            IGenericRepository<InventoryLog> inventoryLogRepo,
            IDateTimeProvider dateTime,
            ICurrentUserService user,
            IUnitOfWork unitOfWork,
            IPurchaseInventoryService purchaseInventoryService)
        {
            _invoiceRepo = invoiceRepo;
            _detailRepo = detailRepo;
            _returnRepo = returnRepo;
            _allocationRepo = allocationRepo;
            _cashRepo = cashRepo;
            _batchRepo = batchRepo;
            _unitRepo = unitRepo;
            _inventoryBalanceRepo = inventoryBalanceRepo;
            _inventoryLogRepo = inventoryLogRepo;
            _dateTime = dateTime;
            _user = user;
            _unitOfWork = unitOfWork;
            _purchaseInventoryService = purchaseInventoryService;
        }

        public async Task<Result<bool>> Handle(CancelPurchaseInvoiceCommand request, CancellationToken cancellationToken)
        {
            // 1. التحقق من هوية المستخدم
            int userId = _user.UserId;
            if (userId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            // 2. جلب الفاتورة وفحص حالتها
            var invoice = await _invoiceRepo.GetTrackedAsync(i => i.InvoiceId == request.InvoiceId);
            if (invoice == null)
                return Result<bool>.Failure("فاتورة المشتريات المطلوبة غير موجودة.", 404);

            if (!invoice.IsActive)
                return Result<bool>.Failure("فاتورة المشتريات ملغاة مسبقاً.", 409);

            // 3. منع الإلغاء عند وجود مرتجعات مشتريات فعالة
            bool hasActiveReturns = await _returnRepo.AnyAsync(r => r.PurchaseInvoiceId == invoice.InvoiceId && r.IsActive);
            if (hasActiveReturns)
                return Result<bool>.Failure("لا يمكن إلغاء فاتورة المشتريات لوجود مرتجعات مشتريات فعالة مرتبطة بها.", 409);

            // 4. منع الإلغاء عند وجود سندات سداد لاحقة (PAYMENT)
            bool hasSubsequentPayments = await _allocationRepo.AnyAsync(
                a => a.PurchaseInvoiceID == invoice.InvoiceId
                  && a.IsActive
                  && a.CashTransaction.IsActive
                  && a.CashTransaction.TransactionType == TransactionTypes.Payment);

            if (hasSubsequentPayments)
                return Result<bool>.Failure("لا يمكن إلغاء الفاتورة لوجود سندات سداد لاحقة مرتبطة بها؛ قم بإلغاء سندات السداد أولاً.", 409);

            // 4-ب. حماية الورديات المغلقة عند وجود دفعة نقدية من الصندوق الرئيسي رقم 1
            if (invoice.PeriodId.HasValue)
            {
                bool hasClosedDrawerPayment = await _cashRepo.AnyAsync(
                    ct => ct.PurchaseInvoiceId == invoice.InvoiceId
                       && ct.IsActive
                       && ct.AccountId == SystemAccountConsts.MainCashAccountId
                       && ct.Period != null
                       && ct.Period.IsClosed);

                if (hasClosedDrawerPayment)
                {
                    return Result<bool>.Failure(
                        "لا يمكن إلغاء هذه الفاتورة لأنها تحتوي على دفعة نقدية من درج الكاشير ضمن وردية مغلقة؛ حفاظاً على جرد الوردية، استخدم مرتجع المشتريات بدلاً من الإلغاء.", 409);
                }
            }

            // 5. جلب تفاصيل الفاتورة وبيانات الوحدات
            var details = await _detailRepo.GetListTrackedAsync(d => d.InvoiceId == invoice.InvoiceId && d.IsActive);
            if (details.Count == 0)
                return Result<bool>.Failure("فاتورة المشتريات لا تحتوي على أصناف فعالة لعكسها.", 400);

            var unitIds = details.Select(d => d.UnitId).Distinct().ToList();
            var unitsInfo = await _unitRepo.GetAllAsync(
                selector: u => new { u.UnitId, u.ProductId, ProductName = u.Product.Name },
                predicate: u => unitIds.Contains(u.UnitId));

            var unitsDict = unitsInfo.ToDictionary(u => u.UnitId);

            // ✅ إصلاح 1: حماية ضد نقص بيانات أي وحدة قبل التجميع وفتح الترانزاكشن
            var missingUnitIds = unitIds.Where(id => !unitsDict.ContainsKey(id)).ToList();
            if (missingUnitIds.Count > 0)
                return Result<bool>.Failure($"تعذّر العثور على بيانات وحدات الأصناف التالية: {string.Join(", ", missingUnitIds)}", 400);

            // 6. حساب إجمالي الكميات الأساسية لكل منتج بتقريب مطابق تماماً لحلقة الخصم
            var baseQtyToDeductPerProduct = details
                .GroupBy(d => unitsDict[d.UnitId].ProductId)
                .ToDictionary(
                    g => g.Key,
                    // ✅ إصلاح 2: تقريب كل سطر داخل المجموع لتطابق الفحص مع الخصم الفعلي 100%
                    g => Math.Round(g.Sum(d => Math.Round((d.Quantity + d.BonusQuantity) * d.PiecesPerUnitSnapshot, 3)), 3));

            var productIds = baseQtyToDeductPerProduct.Keys.ToList();

            // 7. فتح الترانزاكشن وعكس المخزون والمالية
            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                DateTime now = _dateTime.Now;

                // 🔒 قفل فاتورة الشراء وأصناف المخزون والـ WAC بترتيب هرمي موحّد (02:DOC ثم 05:INV)
                var lockKeys = productIds
                    .Select(LockKeys.InventoryProduct)
                    .Append(LockKeys.PurchaseInvoiceDocument(invoice.InvoiceId));
                await _unitOfWork.AcquireLocksAsync(lockKeys, cancellationToken);

                // 🛡️ إعادة فحص الحالة مباشرة من SQL بعد القفل (منع Double Cancel أو تداخل مرتجع/سداد)
                if (await _invoiceRepo.AnyAsync(i => i.InvoiceId == invoice.InvoiceId && !i.IsActive))
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<bool>.Failure("فاتورة المشتريات ملغاة مسبقاً.", 409);
                }

                if (await _returnRepo.AnyAsync(r => r.PurchaseInvoiceId == invoice.InvoiceId && r.IsActive))
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<bool>.Failure("لا يمكن إلغاء فاتورة المشتريات لوجود مرتجعات مشتريات فعالة مرتبطة بها.", 409);
                }

                if (await _allocationRepo.AnyAsync(
                    a => a.PurchaseInvoiceID == invoice.InvoiceId
                      && a.IsActive
                      && a.CashTransaction.IsActive
                      && a.CashTransaction.TransactionType == TransactionTypes.Payment))
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<bool>.Failure("لا يمكن إلغاء الفاتورة لوجود سندات سداد لاحقة مرتبطة بها؛ قم بإلغاء سندات السداد أولاً.", 409);
                }

                var balances = await _inventoryBalanceRepo.GetListTrackedAsync(
                    b => b.LocationId == invoice.LocationId && productIds.Contains(b.ProductId));
                var balancesDict = balances.ToDictionary(b => b.ProductId);

                foreach (var kvp in baseQtyToDeductPerProduct)
                {
                    balancesDict.TryGetValue(kvp.Key, out var bal);
                    decimal available = bal?.Quantity ?? 0m;

                    if (available < kvp.Value)
                    {
                        await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                        string prodName = unitsInfo.First(u => u.ProductId == kvp.Key).ProductName;
                        return Result<bool>.Failure(
                            $"لا يمكن إلغاء فاتورة الشراء لأن الصنف ({prodName}) قد تم التصرف بجزء منه أو بيعه (المتاح: {available} حبة، المطلوب سحبه: {kvp.Value} حبة).", 409);
                    }
                }

                // 8. خصم المخزون وتوثيق InventoryLogs وتعطيل تفاصيل الفاتورة
                foreach (var detail in details)
                {
                    var uInfo = unitsDict[detail.UnitId];
                    decimal baseQty = Math.Round((detail.Quantity + detail.BonusQuantity) * detail.PiecesPerUnitSnapshot, 3);

                    var balance = balancesDict[uInfo.ProductId];
                    balance.Quantity = Math.Round(balance.Quantity - baseQty, 3);
                    balance.LastModified = now;
                    balance.UserModified = userId;

                    await _inventoryLogRepo.AddAsync(new InventoryLog
                    {
                        UnitId = detail.UnitId,
                        PurchaseInvoiceId = invoice.InvoiceId,
                        LocationId = invoice.LocationId,
                        ChangeQuantity = -baseQty,
                        BalanceAfterChange = balance.Quantity,
                        ReasonTypeId = InventoryReasonConsts.ReturnOut,
                        LogDate = now,
                        IsActive = true,
                        CreatedAt = now,
                        CreatedBy = userId,
                        LastModified = now,
                        UserModified = userId
                    });

                    detail.IsActive = false;
                    detail.DeactivatedByUserId = userId;
                    detail.DeactivatedDate = now;
                    detail.LastModified = now;
                    detail.UserModified = userId;
                }

                // ✅ إعادة حساب متوسط التكلفة المرجح (WAC) بعد إلغاء فاتورة الشراء
                var costReversals = details
                    .GroupBy(d => unitsDict[d.UnitId].ProductId)
                    .ToDictionary(
                        g => g.Key,
                        g => (
                            BasePieces: Math.Round(g.Sum(d => Math.Round((d.Quantity + d.BonusQuantity) * d.PiecesPerUnitSnapshot, 3)), 3),
                            ValueYER: g.Sum(d => d.SubTotalBaseYer)
                        ));

                await _purchaseInventoryService.AdjustCostOnReversalAsync(costReversals, isAddingBack: false, userId, now);

                // 9. تعطيل تخصيصات الدفعات الفورية ومعاملاتها المالية وحزم الدفع
                var immediateAllocations = await _allocationRepo.GetListTrackedAsync(
                    a => a.PurchaseInvoiceID == invoice.InvoiceId && a.IsActive);

                if (immediateAllocations.Count > 0)
                {
                    var transIds = immediateAllocations.Select(a => a.TransactionID).Distinct().ToList();
                    var batchIds = immediateAllocations.Select(a => a.PaymentBatchID).Distinct().ToList();

                    var transactions = await _cashRepo.GetListTrackedAsync(ct => transIds.Contains(ct.TransactionId) && ct.IsActive);
                    var batches = await _batchRepo.GetListTrackedAsync(pb => batchIds.Contains(pb.PaymentBatchID) && pb.IsActive == true);

                    foreach (var a in immediateAllocations)
                    {
                        a.IsActive = false;
                        a.DeactivatedByUserID = userId;
                        a.DeactivatedDate = now;
                        a.LastModified = now;
                        a.UserModified = userId;
                    }

                    foreach (var ct in transactions)
                    {
                        ct.IsActive = false;
                        ct.DeactivatedByUserId = userId;
                        ct.DeactivatedDate = now;
                        ct.LastModified = now;
                        ct.UserModified = userId;
                    }

                    foreach (var pb in batches)
                    {
                        pb.IsActive = false;
                        pb.DeactivatedByUserID = userId;
                        pb.DeactivatedDate = now;
                        pb.LastModified = now;
                        pb.UserModified = userId;
                    }
                }

                // 10. تعطيل رأس الفاتورة وتوثيق السبب بأمان ضد SQL Truncation
                invoice.IsActive = false;
                invoice.DeactivatedByUserId = userId;
                invoice.DeactivatedDate = now;
                invoice.LastModified = now;
                invoice.UserModified = userId;

                if (!string.IsNullOrWhiteSpace(request.Reason))
                {
                    string cancelNote = $"[إلغاء فاتورة الشراء]: {request.Reason.Trim()}";
                    string combinedNotes = string.IsNullOrWhiteSpace(invoice.Notes)
                        ? cancelNote
                        : $"{invoice.Notes} | {cancelNote}";

                    // ✅ إصلاح 3: حماية ضد تجاوز 1000 حرف
                    invoice.Notes = combinedNotes.Length > 1000 ? combinedNotes[..1000] : combinedNotes;
                }

                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                return Result<bool>.Success(true, 200, $"تم إلغاء فاتورة المشتريات ({invoice.InvoiceNumber}) وعكس أرصدتها بنجاح.");
            }

            catch (ConcurrencyConflictException ex)
            {
                try { await _unitOfWork.RollbackTransactionAsync(CancellationToken.None); } catch { }
                return Result<bool>.Failure(ex.Message, 409);
            }

            catch (Exception ex)
            {
                // ✅ إصلاح 4: حماية Rollback من إخفاء الخطأ الأصلي
                try
                {
                    await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                }
                catch
                {
                    // تجاهل خطأ التراجع لإرجاع الخطأ الأصلي
                }

                return Result<bool>.Failure($"حدث خطأ داخلي أثناء إلغاء فاتورة المشتريات: {ex.Message}", 500);
            }
        }
    }
}