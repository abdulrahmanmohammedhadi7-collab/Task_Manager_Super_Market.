using Application.Common.Models;
using Application.DTOs;
using MediatR;


namespace Application.Features.Products.ProductUnits.Queries.GetUnitsProductById
{
    public sealed record GetUnitsByProductIdQuery(int ProductId, bool? IsActive = true)
        : IRequest<Result<IReadOnlyList<ProductUnitDto>>>;
}
