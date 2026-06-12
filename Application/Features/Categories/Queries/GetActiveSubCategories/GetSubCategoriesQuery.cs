using Application.DTOs;
using MediatR;
using System.Collections.Generic;

namespace Application.Features.Categories.Queries.GetActiveSubCategories
{
    public record GetActiveSubCategoriesQuery(int ParentId) : IRequest<IReadOnlyList<CategorySummaryDto>>;
}