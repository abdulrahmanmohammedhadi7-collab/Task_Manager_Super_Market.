

using Application.Common.Models;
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
            ILocationRepository locationRepo)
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

            var items = await _returnItemRepo.GetListTrackedAsync(
                i => i.PurchaseReturnId == purchaseReturn.PurchaseReturnId && i.IsActive);

            if (items.Count == 0)
                return Result<bool>.Failure("مرتجع المشتريات لا يحتوي على أصناف فعالة لعكسها.", 400);

            var detailIds = items.Select(i => i.DetailId).Distinct().ToList();
            var detailsInfo = await _invoiceDetailRepo.GetAllAsync(
                selector: d => new { d.DetailId, d.UnitId, ProductId = d.Unit.ProductId },
                predicate: d => detailIds.Contains(d.DetailId));
            var detailsDict = detailsInfo.ToDictionary(d => d.DetailId);

            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                DateTime now = _dateTime.Now;
                var productIds = detailsInfo.Select(d => d.ProductId).Distinct().ToList();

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

                // 3. تعطيل رأس المرتجع وتوثيق السبب
                purchaseReturn.IsActive = false;
                purchaseReturn.DeactivatedByUserId = userId;
                purchaseReturn.DeactivatedDate = now;
                purchaseReturn.LastModified = now;
                purchaseReturn.UserModified = userId;

                if (!string.IsNullOrWhiteSpace(request.Reason))
                {
                    string note = $"[إلغاء المرتجع]: {request.Reason.Trim()}";
                    purchaseReturn.Notes = string.IsNullOrWhiteSpace(purchaseReturn.Notes) ? note : $"{purchaseReturn.Notes} | {note}";
                }

                // 4. إعادة تقييم حالة دفع الفاتورة الأصلية (قد يعود عليها دين بعد إلغاء المرتجع!)
                var originalInvoice = await _invoiceRepo.GetTrackedAsync(i => i.InvoiceId == purchaseReturn.PurchaseInvoiceId && i.IsActive);
                if (originalInvoice != null)
                {
                    var otherActiveReturns = await _returnRepo.GetAllAsync(
                        selector: r => r.TotalCreditAmount,
                        predicate: r => r.PurchaseInvoiceId == originalInvoice.InvoiceId
                                     && r.PurchaseReturnId != purchaseReturn.PurchaseReturnId
                                     && r.IsActive);

                    decimal netInvoiceAfterCancel = Math.Max(0m, MoneyCalculator.RoundDecimal(originalInvoice.TotalAmount - otherActiveReturns.Sum()));

                    var activeAllocations = await _allocationRepo.GetAllAsync(
                        selector: a => a.AllocatedAmount,
                        predicate: a => a.PurchaseInvoiceID == originalInvoice.InvoiceId
                                     && a.IsActive && a.CashTransaction.IsActive && a.PaymentBatch.IsActive == true);
                    decimal totalPaid = MoneyCalculator.RoundDecimal(activeAllocations.Sum());

                    int newStatus = totalPaid >= netInvoiceAfterCancel
                        ? PaymentStatusConsts.Paid
                        : (totalPaid > 0m ? PaymentStatusConsts.Partial : PaymentStatusConsts.Credit);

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
            catch (Exception ex)
            {
                await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                return Result<bool>.Failure($"حدث خطأ داخلي أثناء إلغاء مرتجع المشتريات: {ex.Message}", 500);
            }
        }
    }
}
