using Application.Common.Models;
using Application.DTOs.Categories;
using MediatR;

namespace Application.Features.Categories.Queries.GetActiveRootCategories
{
    public sealed record GetActiveRootCategoriesQuery() : IRequest<Result<IReadOnlyList<CategorySummaryDto>>>;
}