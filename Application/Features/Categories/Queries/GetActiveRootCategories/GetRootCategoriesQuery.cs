using Application.DTOs;

using MediatR;
using System.Collections.Generic;

namespace Application.Features.Categories.Queries.GetActiveRootCategories
{
    public record GetActiveRootCategoriesQuery() : IRequest<IReadOnlyList<CategorySummaryDto>>;
}