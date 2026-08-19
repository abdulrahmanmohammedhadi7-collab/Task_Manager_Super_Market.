using Application.Common.Models;
using MediatR;


namespace Application.Features.Products.Commands.DeactivateProducts
{
    public sealed record DeactivateProductCommand(int ProductId) : IRequest<Result<bool>>;
}
