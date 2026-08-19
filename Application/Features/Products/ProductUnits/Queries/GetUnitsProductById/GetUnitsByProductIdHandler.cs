using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using MediatR;


namespace Application.Features.Products.ProductUnits.Queries.GetUnitsProductById
{
    public class GetUnitsByProductIdHandler : IRequestHandler<GetUnitsByProductIdQuery, IReadOnlyList<ProductUnitDto>>
    {
        private readonly IGenericRepository<ProductUnit> _repo;

        public GetUnitsByProductIdHandler(IGenericRepository<ProductUnit> repo)
        {
            _repo = repo;
        }

        public async Task<IReadOnlyList<ProductUnitDto>> Handle(GetUnitsByProductIdQuery request, CancellationToken cancellationToken)
        {
            return await _repo.GetAllAsync( selector: u => new ProductUnitDto
            {
                UnitId = u.UnitId,
                ProductId = u.ProductId,
                ProductName = u.Product.Name,
                UnitName = u.UnitName,
                Barcode = u.Barcode,
                PiecesPerUnit = u.PiecesPerUnit,
                CurrencySymbol = u.Currency.Symbol,
                SalePrice = u.SalePrice
            },
              predicate: u => u.ProductId == request.ProductId && u.IsActive == true
              );
        }
    }

}
