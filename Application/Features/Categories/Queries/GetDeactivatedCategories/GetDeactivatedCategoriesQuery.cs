using Application.Common.Models;
using Application.DTOs.Categories;
using MediatR;


namespace Application.Features.Categories.Queries.GetDeactivatedCategories
{
    public sealed record GetDeactivatedCategoriesQuery() : IRequest<Result<IReadOnlyList<CategorySummaryDto>>>;
}
