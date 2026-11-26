using Application.Common.Models;
using Application.DTOs;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;


namespace Application.Features.Products.ProductUnits.Queries.GetUnitsProductById
{
    public class GetUnitsByProductIdQueryHandler: IRequestHandler<GetUnitsByProductIdQuery, Result<IReadOnlyList<ProductUnitDto>>>
    {
        private readonly IGenericRepository<ProductUnit> _repo;
        public GetUnitsByProductIdQueryHandler(IGenericRepository<ProductUnit> repo) => _repo = repo;

        public async Task<Result<IReadOnlyList<ProductUnitDto>>> Handle(GetUnitsByProductIdQuery request, CancellationToken cancellationToken)
        {
            if (request.ProductId <= 0)
                return Result<IReadOnlyList<ProductUnitDto>>.Failure("رقم المنتج غير صالح.", 400);

            var units = await _repo.GetAllAsync(
                selector: u => new ProductUnitDto(
                    u.UnitId,
                    u.ProductId,
                    u.Product.Name,
                    u.UnitName,
                    u.Barcode,
                    u.PiecesPerUnit,
                    u.Currency.Symbol,
                    u.SalePrice
                ),
                predicate: u => u.ProductId == request.ProductId
                             && (!request.IsActive.HasValue || u.IsActive == request.IsActive.Value),
                orderBy: q => q.OrderBy(u => u.PiecesPerUnit)
                               .ThenBy(u => u.UnitName)
            );

            return Result<IReadOnlyList<ProductUnitDto>>.Success(units, 200, "تم جلب وحدات المنتج بنجاح.");
        }
    }
}


