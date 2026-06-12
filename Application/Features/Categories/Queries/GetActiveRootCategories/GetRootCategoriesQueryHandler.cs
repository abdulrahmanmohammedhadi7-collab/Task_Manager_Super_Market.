using Application.DTOs;
using Application.Features.Categories.Queries.GetActiveRootCategories;
using Application.Interfaces;
using MediatR;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Features.Categories.Queries.GetRootCategories
{
    public class GetActiveRootCategoriesHandler : IRequestHandler<GetActiveRootCategoriesQuery, IReadOnlyList<CategorySummaryDto>>
    {
        private readonly ICategoryRepository _repository;
        public GetActiveRootCategoriesHandler(ICategoryRepository repository) => _repository = repository;

        public async Task<IReadOnlyList<CategorySummaryDto>> Handle(GetActiveRootCategoriesQuery request, CancellationToken cancellationToken)
        {
            var categories = await _repository.GetActiveRootCategoriesAsync();
            return categories.Select(c => new CategorySummaryDto {
                CategoryId = c.CategoryId,
                Name = c.Name,
                ParentCategoryId = c.ParentCategoryId 
            }).ToList();
        }
    }
}