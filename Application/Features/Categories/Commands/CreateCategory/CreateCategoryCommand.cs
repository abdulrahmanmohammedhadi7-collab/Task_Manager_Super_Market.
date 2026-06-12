using MediatR;

namespace Application.Features.Categories.Commands.CreateCategory
{
    public sealed record CreateCategoryCommand(string Name, int? ParentCategoryId) : IRequest<int>;
}
