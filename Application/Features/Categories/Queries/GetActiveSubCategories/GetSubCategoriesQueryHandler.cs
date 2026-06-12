using Application.DTOs;
using Application.Features.Categories.Queries.GetActiveSubCategories;
using Application.Interfaces;
using MediatR;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Features.Categories.Queries.GetSubCategories
{
    public class GetActiveSubCategoriesHandler : IRequestHandler<GetActiveSubCategoriesQuery, IReadOnlyList<CategorySummaryDto>>
    {
        private readonly ICategoryRepository _repository;
        public GetActiveSubCategoriesHandler(ICategoryRepository repository) => _repository = repository;

        public async Task<IReadOnlyList<CategorySummaryDto>> Handle(GetActiveSubCategoriesQuery request, CancellationToken cancellationToken)
        {
            var categories = await _repository.GetActiveSubCategoriesAsync(request.ParentId);
            return categories.Select(c => new CategorySummaryDto { CategoryId = c.CategoryId, Name = c.Name, ParentCategoryId = c.ParentCategoryId }).ToList();
        }
    }
}