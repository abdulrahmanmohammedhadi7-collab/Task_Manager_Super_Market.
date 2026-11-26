using Application.Common.Models;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;


namespace Application.Features.Products.ProductUnits.Commands.UpdateProductUnit
{
    public class UpdateProductUnitHandler : IRequestHandler<UpdateProductUnitCommand, Result<bool>>
    {
        private readonly IGenericRepository<ProductUnit> _productUnitRepo;
        private readonly IProductRepository _productRepo;
        private readonly IGenericRepository<Currency> _currencyRepo;
        private readonly IGenericRepository<ProductPriceHistory> _priceHistoryRepo;
        private readonly IGenericRepository<InventoryLog> _inventoryLogRepo;
        private readonly IGenericRepository<OrderDetail> _orderDetailRepo;
        private readonly IGenericRepository<PurchaseInvoiceDetail> _purchaseDetailRepo;
        private readonly IGenericRepository<TransferDetail> _transferDetailRepo;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _user;

        public UpdateProductUnitHandler(
             IGenericRepository<ProductUnit> productUnitRepo,
            IGenericRepository<Currency> currencyRepo,
            IProductRepository productRepo,
            IGenericRepository<ProductPriceHistory> priceHistoryRepo,
            IGenericRepository<InventoryLog> inventoryLogRepo,
            IGenericRepository<OrderDetail> orderDetailRepo,
            IGenericRepository<PurchaseInvoiceDetail> purchaseDetailRepo,
            ICurrentUserService user,
            IUnitOfWork unitOfWork,
            IGenericRepository<TransferDetail> transferDetailRepo)
        {
            _productUnitRepo = productUnitRepo;
            _currencyRepo = currencyRepo;
            _productRepo = productRepo;
            _priceHistoryRepo = priceHistoryRepo;
            _inventoryLogRepo = inventoryLogRepo;
            _orderDetailRepo = orderDetailRepo;
            _purchaseDetailRepo = purchaseDetailRepo;
            _user = user;
            _unitOfWork = unitOfWork;
            _transferDetailRepo = transferDetailRepo;
        }

        public async Task<Result<bool>> Handle(UpdateProductUnitCommand request, CancellationToken cancellationToken)
        {
            var unit = await _productUnitRepo.GetByIdAsync(request.UnitId);

            if (unit == null)
                return Result<bool>.Failure("لا يمكن تعديل وحدة المنتج لانها غير موجودة", 404);

            if (!unit.IsActive)
                return Result<bool>.Failure("لا يمكن تعديل وحدة المنتج لأنها غير نشطة.");


            // 1. 🛡️ حماية البيانات التاريخية: منع تغيير (المنتج الأب) أو (معامل التحويل PiecesPerUnit) إذا استُخدمت الوحدة في حركات سابقة!
            if (unit.ProductId != request.ProductId || unit.PiecesPerUnit != request.PiecesPerUnit)
            {
                bool isUsedInTransactions =
                    await _inventoryLogRepo.AnyAsync(l => l.UnitId == request.UnitId) ||
                    await _orderDetailRepo.AnyAsync(od => od.UnitId == request.UnitId) ||
                    await _purchaseDetailRepo.AnyAsync(pd => pd.UnitId == request.UnitId) ||
                    await _transferDetailRepo.AnyAsync(td => td.UnitId == request.UnitId);

                if (isUsedInTransactions)
                {
                    return Result<bool>.Failure(
                        "عفواً، لا يمكن تغيير (المنتج المرتبط) أو (معامل التحويل PiecesPerUnit) لوحدة سبق استخدامها في فواتير أو حركات مخزنية حفاظاً على سلامة المخزون! يمكنك تعطيل هذه الوحدة وإنشاء وحدة جديدة.");
                }

                // إذا لم تُستخدم من قبل وأراد تغيير المنتج، نتأكد أن المنتج الجديد موجود ونشط
                if (unit.ProductId != request.ProductId)
                {
                    if (!await _productRepo.AnyAsync(c => c.ProductId == request.ProductId && c.IsActive))
                        return Result<bool>.Failure("المنتج المحدد غير موجود أو موقوف.", 404);
                }
            }


            // 2. فحص العملة إذا تغيرت
            if (unit.CurrencyId != request.CurrencyId)
            {
                if (!await _currencyRepo.AnyAsync(c => c.CurrencyId == request.CurrencyId && c.IsActive))
                    return Result<bool>.Failure("العملة المحددة غير موجودة أو موقوفة.", 404);
            }

            DateTime now = DateTime.Now;
            bool isPriceChanged = unit.SalePrice != request.SalePrice;

            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                // 3. 🌟 إذا تغير سعر البيع (SalePrice)، نوثق التغيير في جدول ProductPriceHistory (إغلاق القديم وفتح سطر جديد)!
                if (isPriceChanged)
                {
                    var currentHistory = await _priceHistoryRepo.GetTrackedAsync(
                        h => h.UnitId == unit.UnitId && h.IsCurrent == true && h.IsActive == true);

                    decimal currentCost = 0;
                    if (currentHistory != null)
                    {
                        currentCost = currentHistory.EffectiveCost;
                        currentHistory.IsCurrent = false;
                        currentHistory.EndDate = now;
                        currentHistory.LastModified = now;
                        currentHistory.UserModified = _user.UserId;
                    }

                    var newPriceHistory = new ProductPriceHistory
                    {
                        UnitId = unit.UnitId,
                        EffectivePrice = request.SalePrice,
                        EffectiveCost = currentCost, // نحتفظ بنفس التكلفة الحالية
                        ChangeDate = now,
                        EndDate = null,
                        IsCurrent = true,
                        IsActive = true,
                        CreatedAt = now,
                        CreatedBy = _user.UserId,
                        LastModified = now,
                        UserModified = _user.UserId
                    };

                    await _priceHistoryRepo.AddAsync(newPriceHistory);
                }

                // 6. تحديث بيانات الوحدة
                unit.ProductId = request.ProductId;
                unit.UnitName = request.UnitName;
                unit.Barcode = request.Barcode;
                unit.PiecesPerUnit = request.PiecesPerUnit;
                unit.CurrencyId = request.CurrencyId;
                unit.SalePrice = request.SalePrice;
                unit.LastModified = now;
                unit.UserModified = _user.UserId;

                await _unitOfWork.CommitTransactionAsync(cancellationToken);
                return Result<bool>.Success(true, 200, "تم تحديث وحدة المنتج بنجاح.");
            }
            catch (Exception ex)
            {
                await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                return Result<bool>.Failure($"حدث خطأ أثناء تحديث وحدة المنتج: {ex.Message}");
            }
        }
    }
}
    

