using Application.DTOs;
using MediatR;

namespace Application.Features.Categories.Queries.GetActiveSubCategories
{
    public sealed record GetActiveSubCategoriesQuery(int ParentId) : IRequest<IReadOnlyList<CategorySummaryDto>>;
}