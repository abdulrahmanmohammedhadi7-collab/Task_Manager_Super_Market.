using Application.DTOs;
using MediatR;


namespace Application.Features.Products.Queries.GetActiveProductsByCategory
{
    public sealed record GetActiveProductsByCategoryQuery(int CategoryId) : IRequest<IReadOnlyList<ProductDto>>;

}
