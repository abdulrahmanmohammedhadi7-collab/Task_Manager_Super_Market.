using Application.DTOs;
using MediatR;


namespace Application.Features.Categories.Queries.GetDeactivatedCategories
{
    public sealed record GetDeactivatedCategoriesQuery() : IRequest<IReadOnlyList<CategorySummaryDto>>;
}
