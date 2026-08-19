using Application.Common.Models;
using MediatR;


namespace Application.Features.Categories.Commands.ReactiveCategory
{
    public sealed record ReactivateCategoryCommand(int CategoryId) : IRequest<Result<bool>>;
}
