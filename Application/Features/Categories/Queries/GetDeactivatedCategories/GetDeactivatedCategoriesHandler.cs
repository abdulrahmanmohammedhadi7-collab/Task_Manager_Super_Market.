using Application.Common.Models;
using Application.DTOs.Categories;
using Application.Interfaces.Persistence;
using MediatR;


namespace Application.Features.Categories.Queries.GetDeactivatedCategories
{
    public class GetDeactivatedCategoriesHandler : IRequestHandler<GetDeactivatedCategoriesQuery, Result<IReadOnlyList<CategorySummaryDto>>>
    {
        private readonly ICategoryRepository _repository;
        public GetDeactivatedCategoriesHandler(ICategoryRepository repository) => _repository = repository;

        public async Task<Result<IReadOnlyList<CategorySummaryDto>>> Handle(GetDeactivatedCategoriesQuery request, CancellationToken cancellationToken)
        {
            var deactivatedCategories = await _repository.GetAllAsync(

               selector: c => new CategorySummaryDto
               (
                  c.CategoryId,
                  c.Name,
                  c.ParentCategoryId
               )
               , u => u.IsActive == false);

            return Result<IReadOnlyList<CategorySummaryDto>>.Success(deactivatedCategories);

            
        }
    }
}
