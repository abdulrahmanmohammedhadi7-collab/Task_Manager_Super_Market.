using Application.DTOs;
using MediatR;


namespace Application.Features.Products.Queries.GetQuickItems
{
    public sealed record GetQuickItemsQuery() : IRequest<IReadOnlyList<ProductDto>>;
}
