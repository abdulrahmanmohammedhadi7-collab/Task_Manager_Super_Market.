using Application.DTOs;
using MediatR;


namespace Application.Features.Products.Commands.ReactiveateProducts
{
    public record ReactivateProductCommand(int ProductId) : IRequest<ReactivateProductResponse>;
}
