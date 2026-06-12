using Application.DTOs;
using MediatR;


namespace Application.Features.Products.Queries.GetProductById
{
    public record GetProductByIdQuery(int ProductId) : IRequest<ProductDetailsDto>;
}
