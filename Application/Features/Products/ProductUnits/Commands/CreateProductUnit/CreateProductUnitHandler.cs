using Application.Common.Models;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;


namespace Application.Features.Products.ProductUnits.Commands.CreateProductUnit
{
    public class CreateProductUnitHandler : IRequestHandler<CreateProductUnitCommand, Result<int>>
    {
        private readonly IGenericRepository<ProductUnit> _ProductUnitrepo;
        private readonly IProductRepository _Productrepo;
        private readonly ICurrentUserService _user;
        private readonly IGenericRepository<Currency> _currencyRepository;

        public CreateProductUnitHandler(IGenericRepository<ProductUnit> repo, IProductRepository productRepository, IGenericRepository<Currency> currencyRepository , ICurrentUserService user)
        {
            _ProductUnitrepo = repo;
            _user = user;
            _Productrepo = productRepository;
            _currencyRepository = currencyRepository;
        }

        public async Task<Result<int>> Handle(CreateProductUnitCommand request, CancellationToken cancellationToken)
        {
            //(هل المنتج والعملة فعالين؟)
            if (!await _Productrepo.AnyAsync(c => c.ProductId == request.ProductId && c.IsActive))
               return Result<int>.Failure("المنتج غير موجود أو موقوف.");

            if (!await _currencyRepository.AnyAsync(c => c.CurrencyId == request.CurrencyId && c.IsActive))
               return Result<int>.Failure("العملة غير موجودة أو موقوفة.");

            var adminId = _user.UserId;


            var unit = new ProductUnit
            {
                ProductId = request.ProductId,
                UnitName = request.UnitName.Trim(),
                Barcode = request.Barcode.Trim(),
                PiecesPerUnit = request.PiecesPerUnit,
                CurrencyId = request.CurrencyId,
                SalePrice = request.SalePrice,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = adminId,
                LastModified = DateTime.UtcNow,
                UserModified = adminId
            };

            await _ProductUnitrepo.AddAsync(unit);
            await _ProductUnitrepo.SaveChangesAsync(); 

            return Result<int>.Success(unit.UnitId,201);
        }
    }
}
