using Application.DTOs;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Categories.Queries.GetDeactivatedCategories
{
    public record GetDeactivatedCategoriesQuery() : IRequest<IReadOnlyList<CategorySummaryDto>>;
}
