using Application.Common.Models;
using Application.DTOs.Categories;
using MediatR;


namespace Application.Features.Categories.Queries.GetLeafCategories
{

    public sealed record GetLeafCategoriesQuery(): IRequest<Result<IReadOnlyList<CategorySummaryDto>>>;
}
