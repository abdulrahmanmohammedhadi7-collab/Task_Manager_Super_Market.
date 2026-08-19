using Application.Common.Models;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;


namespace Application.Features.Products.ProductUnits.Commands.UpdateProductUnit
{
    public class UpdateProductUnitHandler : IRequestHandler<UpdateProductUnitCommand, Result<bool>>
    {
        private readonly IGenericRepository<ProductUnit> _ProductUnitRepo;
        private readonly IProductRepository _ProductRepo;
        private readonly IGenericRepository<Currency> _currencyRepository;
        private readonly ICurrentUserService _user;

        public UpdateProductUnitHandler(IGenericRepository<ProductUnit> repo, IGenericRepository<Currency> currencyRepository, IProductRepository productRepository, ICurrentUserService user)
        {   _ProductUnitRepo = repo;
            _user = user;
            _ProductRepo = productRepository;
            _currencyRepository = currencyRepository;
        }

        public async Task<Result<bool>> Handle(UpdateProductUnitCommand request, CancellationToken cancellationToken)
        {
            var unit = await _ProductUnitRepo.GetByIdAsync(request.UnitId);

            if (unit == null)
                return Result<bool>.Failure("لا يمكن تعديل وحدة المنتج لانها غير موجودة", 404);

            if (!unit.IsActive)
                return Result<bool>.Failure("لا يمكن تعديل وحدة المنتج لأنها غير نشطة.");


            if(unit.ProductId != request.ProductId)
            {
                if (!await _ProductRepo.AnyAsync(c => c.ProductId == request.ProductId && c.IsActive))
                    return Result<bool>.Failure("المنتج غير موجود أو موقوف.",404);
            }

            if(unit.CurrencyId != request.CurrencyId)
            {
                if (!await _currencyRepository.AnyAsync(c => c.CurrencyId == request.CurrencyId && c.IsActive))
                    return Result<bool>.Failure("العملة غير موجودة أو موقوفة.", 404);
            }

            unit.UnitName = request.UnitName.Trim();
            unit.Barcode = request.Barcode.Trim();
            unit.PiecesPerUnit = request.PiecesPerUnit;
            unit.CurrencyId = request.CurrencyId;
            unit.SalePrice = request.SalePrice;

            unit.LastModified = DateTime.UtcNow;
            unit.UserModified = _user.UserId;

            await _ProductUnitRepo.SaveChangesAsync(); 

            return Result<bool>.Success(true);
        }
    }
}
