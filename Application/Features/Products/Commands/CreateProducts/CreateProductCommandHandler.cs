using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;


namespace Application.Features.Products.Commands.CreateProducts
{
    public class CreateProductCommandHandler : IRequestHandler<CreateProductCommand, Result<int>>
    {
        private readonly IProductRepository _productRepo;
        private readonly IGenericRepository<ProductUnit> _unitRepo;
        private readonly IGenericRepository<ProductPriceHistory> _priceHistoryRepo;
        private readonly ISupplierRepository _supplierRepo;
        private readonly IGenericRepository<Domain.Entities.TaxClass> _taxRepo;
        private readonly IGenericRepository<Currency> _currencyRepo;
        private readonly ISettingsCacheService _settingsCache;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _currentUser;
        private readonly IUnitOfWork _unitOfWork;

        public CreateProductCommandHandler(
            IProductRepository productRepo,
            IGenericRepository<ProductUnit> unitRepo,
            IGenericRepository<ProductPriceHistory> priceHistoryRepo,
            ISupplierRepository supplierRepo,
            IGenericRepository<Domain.Entities.TaxClass> taxRepo,
            IGenericRepository<Currency> currencyRepo,
            ISettingsCacheService settingsCache,
            IDateTimeProvider dateTime,
            ICurrentUserService currentUser,
            IUnitOfWork unitOfWork)
        {
            _productRepo = productRepo;
            _unitRepo = unitRepo;
            _priceHistoryRepo = priceHistoryRepo;
            _supplierRepo = supplierRepo;
            _taxRepo = taxRepo;
            _currencyRepo = currencyRepo;
            _settingsCache = settingsCache;
            _dateTime = dateTime;
            _currentUser = currentUser;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<int>> Handle(CreateProductCommand request, CancellationToken cancellationToken)
        {
            int adminId = _currentUser.UserId;
            if (adminId <= 0)
                return Result<int>.Failure("بيانات المستخدم غير صالحة.", 401);

            // 1. فحص صحة الروابط الأب للمنتج (القسم النهائي، المورد، فئة الضريبة)
            if (!await _productRepo.IsValidLeafCategoryAsync(request.CategoryId))
                return Result<int>.Failure("القسم المختار غير صالح أو موقوف أو ليس قسماً نهائياً.", 400);

            if (request.SupplierId.HasValue)
            {
                if (!await _supplierRepo.AnyAsync(s => s.SupplierId == request.SupplierId.Value && s.IsActive))
                    return Result<int>.Failure("المورد المحدد غير موجود أو موقوف.", 400);
            }

            if (!await _taxRepo.AnyAsync(t => t.TaxClassId == request.TaxClassId && t.IsActive))
                return Result<int>.Failure("فئة الضريبة غير موجودة أو موقوفة.", 400);

            // 2. فحص فعالية جميع العملات المستخدمة في الوحدات في استعلام واحد
            var currencyIds = request.Units.Select(u => u.CurrencyId).Distinct().ToList();
            var activeCurrencies = await _currencyRepo.GetAllAsync(
                selector: c => c.CurrencyId,
                predicate: c => currencyIds.Contains(c.CurrencyId) && c.IsActive);

            if (activeCurrencies.Count != currencyIds.Count)
                return Result<int>.Failure("إحدى العملات المختارة لوحدات المنتج غير موجودة أو معطّلة.", 400);

            // 3. تحديد الحد الأدنى للمخزون (من الطلب أو من إعدادات النظام Settings Cache)
            decimal minStockLevel = request.MinStockLevel
                ?? await _settingsCache.GetDecimalAsync(SettingKeys.DefaultMinStock, 5m, cancellationToken);

            DateTime now = _dateTime.Now;

            // 4. حفظ المنتج + وحداته + السجل التاريخي الأول لكل وحدة في معاملة ذرية واحدة
            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                var product = new Product
                {
                    Name = request.Name.Trim(),
                    CategoryId = request.CategoryId,
                    SupplierId = request.SupplierId,
                    TaxClassId = request.TaxClassId,
                    MinStockLevel = minStockLevel,
                    ImagePath = string.IsNullOrWhiteSpace(request.ImagePath) ? null : request.ImagePath.Trim(),
                    IsReturnable = request.IsReturnable,
                    IsQuickItem = request.IsQuickItem,
                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = adminId,
                    LastModified = now,
                    UserModified = adminId
                };

                await _productRepo.AddAsync(product);
                await _unitOfWork.SaveChangesAsync(cancellationToken); // لتوليد product.ProductId

                foreach (var unitDto in request.Units)
                {
                    var unit = new ProductUnit
                    {
                        ProductId = product.ProductId,
                        UnitName = unitDto.UnitName.Trim(),
                        Barcode = unitDto.Barcode.Trim(),
                        PiecesPerUnit = unitDto.PiecesPerUnit,
                        CurrencyId = unitDto.CurrencyId,
                        SalePrice = unitDto.SalePrice,
                        IsActive = true,
                        CreatedAt = now,
                        CreatedBy = adminId,
                        LastModified = now,
                        UserModified = adminId
                    };

                    await _unitRepo.AddAsync(unit);
                    await _unitOfWork.SaveChangesAsync(cancellationToken); // لتوليد unit.UnitId

                    await _priceHistoryRepo.AddAsync(new ProductPriceHistory
                    {
                        UnitId = unit.UnitId,
                        EffectivePrice = unitDto.SalePrice,
                        EffectiveCost = unitDto.InitialCostYER,
                        ChangeDate = now,
                        EndDate = null,
                        IsCurrent = true,
                        IsActive = true,
                        CreatedAt = now,
                        CreatedBy = adminId,
                        LastModified = now,
                        UserModified = adminId
                    });
                }

                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                return Result<int>.Success(product.ProductId, 201, "تم إنشاء المنتج ووحداته وسجل أسعاره بنجاح.");
            }
            catch (Exception ex)
            {
                await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                return Result<int>.Failure($"حدث خطأ داخلي أثناء إنشاء المنتج: {ex.Message}", 500);
            }
        }
    }
}
