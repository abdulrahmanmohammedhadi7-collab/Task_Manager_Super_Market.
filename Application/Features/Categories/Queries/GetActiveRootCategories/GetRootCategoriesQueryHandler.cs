using Application.DTOs;
using Application.Features.Categories.Queries.GetActiveRootCategories;
using Application.Interfaces;
using MediatR;


namespace Application.Features.Categories.Queries.GetRootCategories
{
    public class GetActiveRootCategoriesHandler : IRequestHandler<GetActiveRootCategoriesQuery, IReadOnlyList<CategorySummaryDto>>
    {
        private readonly ICategoryRepository _repository;
        public GetActiveRootCategoriesHandler(ICategoryRepository repository) => _repository = repository;

        public async Task<IReadOnlyList<CategorySummaryDto>> Handle(GetActiveRootCategoriesQuery request, CancellationToken cancellationToken)
        {
            return await _repository.GetAllAsync(

                selector: c => new CategorySummaryDto
                {
                    CategoryId = c.CategoryId,
                    Name = c.Name,
                    ParentCategoryId = c.ParentCategoryId
                }
                , u => u.ParentCategoryId == null && u.IsActive == true);
          
        }
    }
}