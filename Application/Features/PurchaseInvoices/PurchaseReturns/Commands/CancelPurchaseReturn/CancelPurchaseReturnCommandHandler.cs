using Application.Common.Models;
using Application.Exceptions;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;

namespace Application.Features.PurchaseInvoices.PurchaseReturns.Commands.CancelPurchaseReturn
{
    public class CancelPurchaseReturnCommandHandler : IRequestHandler<CancelPurchaseReturnCommand, Result<bool>>
    {
        private readonly IGenericRepository<PurchaseReturn> _returnRepo;
        private readonly IGenericRepository<PurchaseReturnItem> _returnItemRepo;
        private readonly IGenericRepository<PurchaseInvoice> _invoiceRepo;
        private readonly IGenericRepository<PurchaseInvoiceDetail> _invoiceDetailRepo;
        private readonly IGenericRepository<InventoryBalance> _inventoryBalanceRepo;
        private readonly IGenericRepository<InventoryLog> _inventoryLogRepo;
        private readonly IGenericRepository<CashTransaction> _cashRepo;
        private readonly IGenericRepository<PaymentAllocation> _allocationRepo;
        private readonly ILocationRepository _locationRepo;
        private readonly IPurchaseInventoryService _purchaseInventoryService;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;
        private readonly IUnitOfWork _unitOfWork;

        public CancelPurchaseReturnCommandHandler(
            IGenericRepository<PurchaseReturn> returnRepo,
            IGenericRepository<PurchaseReturnItem> returnItemRepo,
            IGenericRepository<PurchaseInvoice> invoiceRepo,
            IGenericRepository<PurchaseInvoiceDetail> invoiceDetailRepo,
            IGenericRepository<InventoryBalance> inventoryBalanceRepo,
            IGenericRepository<InventoryLog> inventoryLogRepo,
            IGenericRepository<CashTransaction> cashRepo,
            IGenericRepository<PaymentAllocation> allocationRepo,
            IDateTimeProvider dateTime,
            ICurrentUserService user,
            IUnitOfWork unitOfWork,
            ILocationRepository locationRepo,
            IPurchaseInventoryService purchaseInventoryService)
        {
            _returnRepo = returnRepo;
            _returnItemRepo = returnItemRepo;
            _invoiceRepo = invoiceRepo;
            _invoiceDetailRepo = invoiceDetailRepo;
            _inventoryBalanceRepo = inventoryBalanceRepo;
            _inventoryLogRepo = inventoryLogRepo;
            _cashRepo = cashRepo;
            _allocationRepo = allocationRepo;
            _dateTime = dateTime;
            _user = user;
            _unitOfWork = unitOfWork;
            _locationRepo = locationRepo;
            _purchaseInventoryService = purchaseInventoryService;
        }

        public async Task<Result<bool>> Handle(CancelPurchaseReturnCommand request, CancellationToken cancellationToken)
        {
            int userId = _user.UserId;
            if (userId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var purchaseReturn = await _returnRepo.GetTrackedAsync(r => r.PurchaseReturnId == request.PurchaseReturnId);
            if (purchaseReturn == null)
                return Result<bool>.Failure("مرتجع المشتريات المطلوب غير موجود.", 404);

            if (!purchaseReturn.IsActive)
                return Result<bool>.Failure("مرتجع المشتريات ملغى مسبقاً.", 409);

            bool isLocationActive = await _locationRepo.AnyAsync(
                l => l.LocationId == purchaseReturn.LocationId && l.IsActive);

            if (!isLocationActive)
                return Result<bool>.Failure("لا يمكن إلغاء مرتجع المشتريات لأن المخزن المرتبط به معطّل حالياً.", 400);

            // ✅ إصلاح 1: حماية الورديات المغلقة عند وجود حركة نقدية مستردة في درج الصندوق الرئيسي رقم 1
            bool hasClosedDrawerReceipt = await _cashRepo.AnyAsync(
                ct => ct.PurchaseReturnId == purchaseReturn.PurchaseReturnId
                   && ct.IsActive
                   && ct.AccountId == SystemAccountConsts.MainCashAccountId
                   && ct.Period != null
                   && ct.Period.IsClosed);

            if (hasClosedDrawerReceipt)
                return Result<bool>.Failure("لا يمكن إلغاء مرتجع المشتريات لأن له حركة نقدية على درج الصندوق الرئيسي ضمن وردية مغلقة.", 409);

            var items = await _returnItemRepo.GetListTrackedAsync(
                i => i.PurchaseReturnId == purchaseReturn.PurchaseReturnId && i.IsActive);

            if (items.Count == 0)
                return Result<bool>.Failure("مرتجع المشتريات لا يحتوي على أصناف فعالة لعكسها.", 400);

            var detailIds = items.Select(i => i.DetailId).Distinct().ToList();
            var detailsInfo = await _invoiceDetailRepo.GetAllAsync(
                selector: d => new { d.DetailId, d.UnitId, ProductId = d.Unit.ProductId },
                predicate: d => detailIds.Contains(d.DetailId));
            var detailsDict = detailsInfo.ToDictionary(d => d.DetailId);

            // ✅ إصلاح 2: فحص توفر جميع سطور الفاتورة الأصلية قبل فتح الترانزاكشن
            var missingDetailIds = detailIds.Where(id => !detailsDict.ContainsKey(id)).ToList();
            if (missingDetailIds.Count > 0)
                return Result<bool>.Failure($"تعذّر العثور على بيانات سطور فاتورة الشراء الأصلية: {string.Join(", ", missingDetailIds)}", 400);

            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                DateTime now = _dateTime.Now;
                var productIds = detailsInfo.Select(d => d.ProductId).Distinct().ToList();

                // 🔒 قفل فاتورة الشراء الأصلية وأصناف المخزون والـ WAC بترتيب هرمي موحّد (02:DOC ثم 05:INV)
                var lockKeys = productIds
                    .Select(LockKeys.InventoryProduct)
                    .Append(LockKeys.PurchaseInvoiceDocument(purchaseReturn.PurchaseInvoiceId));
                await _unitOfWork.AcquireLocksAsync(lockKeys, cancellationToken);

                // 🛡️ إعادة فحص عدم إلغاء المرتجع مسبقاً من SQL بعد القفل
                if (await _returnRepo.AnyAsync(r => r.PurchaseReturnId == purchaseReturn.PurchaseReturnId && !r.IsActive))
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<bool>.Failure("مرتجع المشتريات ملغى مسبقاً.", 409);
                }


                var balances = await _inventoryBalanceRepo.GetListTrackedAsync(
                    b => b.LocationId == purchaseReturn.LocationId && productIds.Contains(b.ProductId));
                var balancesDict = balances.ToDictionary(b => b.ProductId);

                // 1. إعادة الكميات المرتجعة إلى المخزن وتسجيل قيود دخول عكسية وتعطيل سطور المرتجع
                foreach (var item in items)
                {
                    var dInfo = detailsDict[item.DetailId];
                    decimal baseQty = Math.Round(item.QuantityReturned * item.PiecesPerUnitSnapshot, 3);

                    if (balancesDict.TryGetValue(dInfo.ProductId, out var bal))
                    {
                        bal.Quantity = Math.Round(bal.Quantity + baseQty, 3);
                        bal.LastModified = now;
                        bal.UserModified = userId;
                    }
                    else
                    {
                        bal = new InventoryBalance
                        {
                            LocationId = purchaseReturn.LocationId,
                            ProductId = dInfo.ProductId,
                            Quantity = baseQty,
                            CreatedAt = now,
                            CreatedBy = userId,
                            LastModified = now,
                            UserModified = userId
                        };
                        await _inventoryBalanceRepo.AddAsync(bal);
                        balancesDict[dInfo.ProductId] = bal;
                    }

                    await _inventoryLogRepo.AddAsync(new InventoryLog
                    {
                        UnitId = dInfo.UnitId,
                        PurchaseReturnId = purchaseReturn.PurchaseReturnId,
                        LocationId = purchaseReturn.LocationId,
                        ChangeQuantity = baseQty,
                        BalanceAfterChange = bal.Quantity,
                        ReasonTypeId = InventoryReasonConsts.Purchase,
                        LogDate = now,
                        IsActive = true,
                        CreatedAt = now,
                        CreatedBy = userId,
                        LastModified = now,
                        UserModified = userId
                    });

                    item.IsActive = false;
                    item.DeactivatedByUserId = userId;
                    item.DeactivatedDate = now;
                    item.LastModified = now;
                    item.UserModified = userId;
                }


                // ✅ إعادة حساب متوسط التكلفة المرجح (WAC) بعد إلغاء مرتجع المشتريات
                var costRestorations = items
                    .GroupBy(i => detailsDict[i.DetailId].ProductId)
                    .ToDictionary(
                        g => g.Key,
                        g => (
                            BasePieces: Math.Round(g.Sum(i => Math.Round(i.QuantityReturned * i.PiecesPerUnitSnapshot, 3)), 3),
                            ValueYER: g.Sum(i => i.SubTotalRefundYer)
                        ));

                await _purchaseInventoryService.AdjustCostOnReversalAsync(costRestorations, isAddingBack: true, userId, now);

                // 2. تعطيل أي حركة قبض نقدية/بنكية مرتبطة بهذا المرتجع
                var linkedCash = await _cashRepo.GetListTrackedAsync(
                    ct => ct.PurchaseReturnId == purchaseReturn.PurchaseReturnId && ct.IsActive);

                foreach (var ct in linkedCash)
                {
                    ct.IsActive = false;
                    ct.DeactivatedByUserId = userId;
                    ct.DeactivatedDate = now;
                    ct.LastModified = now;
                    ct.UserModified = userId;
                }

                // 3. تعطيل رأس المرتجع وتوثيق السبب بأمان ضد SQL Truncation
                purchaseReturn.IsActive = false;
                purchaseReturn.DeactivatedByUserId = userId;
                purchaseReturn.DeactivatedDate = now;
                purchaseReturn.LastModified = now;
                purchaseReturn.UserModified = userId;

                if (!string.IsNullOrWhiteSpace(request.Reason))
                {
                    string note = $"[إلغاء المرتجع]: {request.Reason.Trim()}";
                    string combinedNotes = string.IsNullOrWhiteSpace(purchaseReturn.Notes)
                        ? note
                        : $"{purchaseReturn.Notes} | {note}";

                    // ✅ إصلاح 3: حماية ضد تجاوز 1000 حرف
                    purchaseReturn.Notes = combinedNotes.Length > 1000 ? combinedNotes[..1000] : combinedNotes;
                }

                // 4. إعادة تقييم حالة دفع الفاتورة الأصلية بمطابقة 100% مع View_SupplierOutstandingInvoices
                var originalInvoice = await _invoiceRepo.GetTrackedAsync(i => i.InvoiceId == purchaseReturn.PurchaseInvoiceId && i.IsActive);
                if (originalInvoice != null)
                {
                    var otherActiveReturns = await _returnRepo.GetAllAsync(
                        selector: r => new { r.PurchaseReturnId, r.TotalCreditAmount },
                        predicate: r => r.PurchaseInvoiceId == originalInvoice.InvoiceId
                                     && r.PurchaseReturnId != purchaseReturn.PurchaseReturnId
                                     && r.IsActive);

                    decimal netInvoiceAfterCancel = Math.Max(0m, MoneyCalculator.RoundDecimal(
                        originalInvoice.TotalAmount - otherActiveReturns.Sum(r => r.TotalCreditAmount)));

                    var activeAllocations = await _allocationRepo.GetAllAsync(
                        selector: a => a.AllocatedAmount,
                        predicate: a => a.PurchaseInvoiceID == originalInvoice.InvoiceId
                                     && a.IsActive
                                     && a.CashTransaction.IsActive
                                     && !a.CashTransaction.IsIncome
                                     && a.CashTransaction.CashFlowDirection == CashFlowDirections.Out
                                     && a.PaymentBatch.IsActive == true);
                    decimal grossPaid = MoneyCalculator.RoundDecimal(activeAllocations.Sum());

                    // ✅ إصلاح 4 (حرج): طرح المبالغ المستردة نقداً/بنكياً من المرتجعات الأخرى الفعالة
                    decimal otherCashRefunds = 0m;
                    var otherReturnIds = otherActiveReturns.Select(r => r.PurchaseReturnId).ToList();
                    if (otherReturnIds.Count > 0)
                    {
                        var otherCash = await _cashRepo.GetAllAsync(
                            selector: ct => ct.OriginalAmount,
                            predicate: ct => ct.IsActive
                                          && ct.IsIncome
                                          && ct.CashFlowDirection == CashFlowDirections.In
                                          && ct.PurchaseReturnId.HasValue
                                          && otherReturnIds.Contains(ct.PurchaseReturnId.Value));
                        otherCashRefunds = MoneyCalculator.RoundDecimal(otherCash.Sum());
                    }

                    decimal netPaid = MoneyCalculator.RoundDecimal(grossPaid - otherCashRefunds);

                    int newStatus = netPaid >= netInvoiceAfterCancel
                        ? PaymentStatusConsts.Paid
                        : (netPaid > 0m ? PaymentStatusConsts.Partial : PaymentStatusConsts.Credit);

                    if (originalInvoice.PaymentStatusId != newStatus)
                    {
                        originalInvoice.PaymentStatusId = newStatus;
                        originalInvoice.LastModified = now;
                        originalInvoice.UserModified = userId;
                    }
                }

                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                return Result<bool>.Success(true, 200, $"تم إلغاء مرتجع المشتريات ({purchaseReturn.ReturnNumber}) وعكس المخزون بنجاح.");
            }

            catch (ConcurrencyConflictException ex)
            {
                try { await _unitOfWork.RollbackTransactionAsync(CancellationToken.None); } catch { }
                return Result<bool>.Failure(ex.Message, 409);
            }

            catch (Exception ex)
            {
                try
                {
                    await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                }
                catch
                {
                    // تجاهل خطأ التراجع لإرجاع الخطأ الأصلي
                }

                return Result<bool>.Failure($"حدث خطأ داخلي أثناء إلغاء مرتجع المشتريات: {ex.Message}", 500);
            }
        }
    }
}