using Application.Common.Models;
using MediatR;


namespace Application.Features.Products.Commands.ReactiveateProducts
{
    public sealed record ReactivateProductCommand(int ProductId) : IRequest<Result<bool>>;
}
