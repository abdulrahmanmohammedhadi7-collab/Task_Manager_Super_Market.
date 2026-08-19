using Application.Common.Models;
using MediatR;


namespace Application.Features.Categories.Commands.DeactivateCategory
{
    public sealed record DeactivateCategoryCommand(int CategoryId) : IRequest<Result<bool>>;
}
