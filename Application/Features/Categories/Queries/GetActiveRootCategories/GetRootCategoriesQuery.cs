using Application.DTOs;
using MediatR;

namespace Application.Features.Categories.Queries.GetActiveRootCategories
{
    public sealed record GetActiveRootCategoriesQuery() : IRequest<IReadOnlyList<CategorySummaryDto>>;
}