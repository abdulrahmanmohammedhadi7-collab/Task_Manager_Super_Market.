using Application.DTOs;
using MediatR;


namespace Application.Features.ProductUnits.Queries.GetUnitProductById
{
    public record GetUnitsByProductIdQuery(int ProductId) : IRequest<IReadOnlyList<ProductUnitDto>>;
}
