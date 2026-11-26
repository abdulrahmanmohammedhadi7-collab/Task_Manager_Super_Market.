using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;


namespace Application.Features.Products.ProductUnits.Commands.CreateProductUnit
{
    public class CreateProductUnitCommandHandler : IRequestHandler<CreateProductUnitCommand, Result<int>>
    {
        private readonly IGenericRepository<ProductUnit> _unitRepo;
        private readonly IGenericRepository<ProductPriceHistory> _priceHistoryRepo;
        private readonly IProductRepository _productRepo;
        private readonly IGenericRepository<Currency> _currencyRepo;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _currentUser;
        private readonly IUnitOfWork _unitOfWork;

        public CreateProductUnitCommandHandler(
            IGenericRepository<ProductUnit> unitRepo,
            IGenericRepository<ProductPriceHistory> priceHistoryRepo,
            IProductRepository productRepo,
            IGenericRepository<Currency> currencyRepo,
            IDateTimeProvider dateTime,
            ICurrentUserService currentUser,
            IUnitOfWork unitOfWork)
        {
            _unitRepo = unitRepo;
            _priceHistoryRepo = priceHistoryRepo;
            _productRepo = productRepo;
            _currencyRepo = currencyRepo;
            _dateTime = dateTime;
            _currentUser = currentUser;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<int>> Handle(CreateProductUnitCommand request, CancellationToken cancellationToken)
        {
            int adminId = _currentUser.UserId;
            if (adminId <= 0)
                return Result<int>.Failure("بيانات المستخدم غير صالحة.", 401);

            if (!await _productRepo.AnyAsync(p => p.ProductId == request.ProductId && p.IsActive))
                return Result<int>.Failure("المنتج الأب غير موجود أو معطّل.", 404);

            if (!await _currencyRepo.AnyAsync(c => c.CurrencyId == request.CurrencyId && c.IsActive))
                return Result<int>.Failure("العملة المحددة غير موجودة أو معطّلة.", 400);

            // حماية الفهرس UQ_ProductUnits_OneBaseUnitPerProduct
            if (request.PiecesPerUnit == 1m)
            {
                bool baseExists = await _unitRepo.AnyAsync(
                    u => u.ProductId == request.ProductId && u.PiecesPerUnit == 1m && u.IsActive);

                if (baseExists)
                    return Result<int>.Failure("هذا المنتج يملك بالفعل وحدة أساسية فعالة (معامل التحويل = 1).", 409);
            }

            DateTime now = _dateTime.Now;

            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                var unit = new ProductUnit
                {
                    ProductId = request.ProductId,
                    UnitName = request.UnitName.Trim(),
                    Barcode = request.Barcode.Trim(),
                    PiecesPerUnit = request.PiecesPerUnit,
                    CurrencyId = request.CurrencyId,
                    SalePrice = request.SalePrice,
                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = adminId,
                    LastModified = now,
                    UserModified = adminId
                };

                await _unitRepo.AddAsync(unit);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                await _priceHistoryRepo.AddAsync(new ProductPriceHistory
                {
                    UnitId = unit.UnitId,
                    EffectivePrice = request.SalePrice,
                    EffectiveCost = request.InitialCostYER,
                    ChangeDate = now,
                    EndDate = null,
                    IsCurrent = true,
                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = adminId,
                    LastModified = now,
                    UserModified = adminId
                });

                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                return Result<int>.Success(unit.UnitId, 201, "تم إضافة وحدة المنتج وسجل سعرها بنجاح.");
            }
            catch (Exception ex)
            {
                await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                return Result<int>.Failure($"حدث خطأ داخلي أثناء إضافة وحدة المنتج: {ex.Message}", 500);
            }
        }
    }
}
