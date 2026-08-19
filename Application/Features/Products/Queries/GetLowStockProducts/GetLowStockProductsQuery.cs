using Application.DTOs;
using MediatR;


namespace Application.Features.Products.Queries.GetLowStockProducts
{
    public sealed record GetLowStockProductsQuery() : IRequest<IReadOnlyList<LowStockProductDto>>;

}
