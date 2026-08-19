using Application.DTOs;
using MediatR;


namespace Application.Features.Categories.Queries.GetLeafCategories
{

    public sealed record GetLeafCategoriesQuery() : IRequest<IReadOnlyList<CategorySummaryDto>>;
}
