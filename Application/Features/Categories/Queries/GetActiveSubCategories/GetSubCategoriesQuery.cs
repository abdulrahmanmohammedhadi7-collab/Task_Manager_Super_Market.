using Application.Common.Models;
using Application.DTOs.Categories;
using MediatR;

namespace Application.Features.Categories.Queries.GetActiveSubCategories
{
    public sealed record GetActiveSubCategoriesQuery(int ParentId) : IRequest<Result<IReadOnlyList<CategorySummaryDto>>>;
}