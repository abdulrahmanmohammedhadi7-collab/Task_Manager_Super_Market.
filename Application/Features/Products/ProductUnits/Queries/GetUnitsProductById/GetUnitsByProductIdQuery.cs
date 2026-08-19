using Application.DTOs;
using MediatR;


namespace Application.Features.Products.ProductUnits.Queries.GetUnitsProductById
{
    public sealed record GetUnitsByProductIdQuery(int ProductId) : IRequest<IReadOnlyList<ProductUnitDto>>;
}
