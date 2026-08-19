using Application.DTOs;
using MediatR;

namespace Application.Features.Categories.Queries.GetCategoryTrees
{
    public sealed record GetCategoryTreeQuery() : IRequest<IReadOnlyList<CategoryTreeDto>>;
}
