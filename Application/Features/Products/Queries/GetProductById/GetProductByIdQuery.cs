using Application.Common.Models;
using Application.DTOs;
using MediatR;


namespace Application.Features.Products.Queries.GetProductById
{
    public sealed record GetProductByIdQuery(int ProductId) : IRequest<Result<ProductDetailsDto>>;
}
