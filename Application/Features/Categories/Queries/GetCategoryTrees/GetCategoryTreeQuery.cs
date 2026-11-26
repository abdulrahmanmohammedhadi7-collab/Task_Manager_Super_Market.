using Application.Common.Models;
using Application.DTOs.Categories;
using MediatR;

namespace Application.Features.Categories.Queries.GetCategoryTrees
{
    public sealed record GetCategoryTreeQuery() : IRequest<Result<IReadOnlyList<CategoryTreeDto>>>;
}
