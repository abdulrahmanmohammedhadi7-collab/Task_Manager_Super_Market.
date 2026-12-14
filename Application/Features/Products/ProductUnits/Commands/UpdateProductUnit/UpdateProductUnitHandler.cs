using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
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
        private readonly IDateTimeProvider _dateTime;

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
            IGenericRepository<TransferDetail> transferDetailRepo,
            IDateTimeProvider dateTime)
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
            _dateTime = dateTime;
        }

        public async Task<Result<bool>> Handle(UpdateProductUnitCommand request, CancellationToken cancellationToken)
        {
            int userId = _user.UserId;
            if (userId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var unit = await _productUnitRepo.GetByIdAsync(request.UnitId);

            if (unit == null)
                return Result<bool>.Failure("لا يمكن تعديل وحدة المنتج لانها غير موجودة", 404);

            if (!unit.IsActive)
                return Result<bool>.Failure("لا يمكن تعديل وحدة المنتج لأنها غير نشطة.", 400);

            // 1. حماية البيانات التاريخية والوحدة الأساسية عند تغيير ProductId أو PiecesPerUnit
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
                        "عفواً، لا يمكن تغيير (المنتج المرتبط) أو (معامل التحويل PiecesPerUnit) لوحدة سبق استخدامها في فواتير أو حركات مخزنية حفاظاً على سلامة المخزون! يمكنك تعطيل هذه الوحدة وإنشاء وحدة جديدة.", 409);
                }

                // ✅ إصلاح 1: منع ترك المنتج الأصلي بدون وحدة أساسية (معامل 1)
                if (unit.PiecesPerUnit == 1m)
                {
                    return Result<bool>.Failure(
                        "لا يمكن تغيير المنتج أو معامل التحويل للوحدة الأساسية (معامل 1) حتى لا يبقى المنتج بدون وحدة أساسية.", 409);
                }

                // ✅ إصلاح 2: منع وجود وحدتين أساسيتين (معامل 1) لنفس المنتج
                if (request.PiecesPerUnit == 1m)
                {
                    bool baseExists = await _productUnitRepo.AnyAsync(
                        u => u.ProductId == request.ProductId && u.UnitId != unit.UnitId && u.PiecesPerUnit == 1m && u.IsActive);

                    if (baseExists)
                        return Result<bool>.Failure("المنتج المحدد يملك بالفعل وحدة أساسية فعالة (معامل التحويل = 1).", 409);
                }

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

            // ✅ إصلاح 3: استخدام IDateTimeProvider بتوقيت اليمن
            DateTime now = _dateTime.Now;
            bool isPriceChanged = unit.SalePrice != request.SalePrice;

            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                // 3. عند تغير سعر البيع: إغلاق السجل القديم في ProductPriceHistory وفتح سجل جديد مع الحفاظ على التكلفة
                if (isPriceChanged)
                {
                    var currentHistory = await _priceHistoryRepo.GetTrackedAsync(
                        h => h.UnitId == unit.UnitId && h.IsCurrent && h.IsActive == true);

                    decimal currentCost = currentHistory?.EffectiveCost ?? 0m;

                    // ✅ إصلاح 4: توحيد تاريخ الإغلاق وبداية السجل الجديد لمنع تداخل التواريخ
                    DateTime effectiveTime = currentHistory != null && now < currentHistory.ChangeDate
                        ? currentHistory.ChangeDate
                        : now;

                    if (currentHistory != null)
                    {
                        currentHistory.IsCurrent = false;
                        currentHistory.EndDate = effectiveTime;
                        currentHistory.LastModified = now;
                        currentHistory.UserModified = userId;
                    }

                    await _priceHistoryRepo.AddAsync(new ProductPriceHistory
                    {
                        UnitId = unit.UnitId,
                        EffectivePrice = request.SalePrice,
                        EffectiveCost = currentCost,
                        ChangeDate = effectiveTime,
                        EndDate = null,
                        IsCurrent = true,
                        IsActive = true,
                        CreatedAt = now,
                        CreatedBy = userId,
                        LastModified = now,
                        UserModified = userId
                    });
                }

                // 4. تحديث بيانات الوحدة مع قص المسافات
                unit.ProductId = request.ProductId;
                unit.UnitName = request.UnitName.Trim();
                unit.Barcode = request.Barcode.Trim();
                unit.PiecesPerUnit = request.PiecesPerUnit;
                unit.CurrencyId = request.CurrencyId;
                unit.SalePrice = request.SalePrice;
                unit.LastModified = now;
                unit.UserModified = userId;

                await _unitOfWork.CommitTransactionAsync(cancellationToken);
                return Result<bool>.Success(true, 200, "تم تحديث وحدة المنتج بنجاح.");
            }
            catch (Exception ex)
            {
                try { await _unitOfWork.RollbackTransactionAsync(CancellationToken.None); } catch { }
                // ✅ إصلاح 5: رمز 500 للاستثناء الداخلي
                return Result<bool>.Failure($"حدث خطأ أثناء تحديث وحدة المنتج: {ex.Message}", 500);
            }
        }
    }
}