using Application.DTOs;
using Application.Features.Categories.Queries.GetActiveSubCategories;
using Application.Interfaces;
using MediatR;

namespace Application.Features.Categories.Queries.GetSubCategories
{
    public class GetActiveSubCategoriesHandler : IRequestHandler<GetActiveSubCategoriesQuery, IReadOnlyList<CategorySummaryDto>>
    {
        private readonly ICategoryRepository _repository;
        public GetActiveSubCategoriesHandler(ICategoryRepository repository) => _repository = repository;

        public async Task<IReadOnlyList<CategorySummaryDto>> Handle(GetActiveSubCategoriesQuery request, CancellationToken cancellationToken)
        {
           return await _repository.GetAllAsync(
               
               selector: c => new CategorySummaryDto
               {
                   CategoryId = c.CategoryId,
                   Name = c.Name,
                   ParentCategoryId = c.ParentCategoryId
               }
               , u => u.ParentCategoryId == request.ParentId && u.IsActive == true);
        }
    }
}