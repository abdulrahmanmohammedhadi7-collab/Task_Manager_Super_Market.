using Application.Common.Models;
using Application.DTOs.Categories;
using Application.Features.Categories.Queries.GetActiveRootCategories;
using Application.Interfaces.Persistence;
using MediatR;


namespace Application.Features.Categories.Queries.GetRootCategories
{
    public class GetActiveRootCategoriesHandler : IRequestHandler<GetActiveRootCategoriesQuery, Result<IReadOnlyList<CategorySummaryDto>>>
    {
        private readonly ICategoryRepository _repository;
        public GetActiveRootCategoriesHandler(ICategoryRepository repository) => _repository = repository;

        public async Task<Result<IReadOnlyList<CategorySummaryDto>>> Handle(GetActiveRootCategoriesQuery request, CancellationToken cancellationToken)
        {
            var categories = await _repository.GetAllAsync(

               selector: c => new CategorySummaryDto(
                         c.CategoryId,
                         c.Name,
                         c.ParentCategoryId)
                , u => u.ParentCategoryId == null && u.IsActive == true);

            return Result<IReadOnlyList<CategorySummaryDto>>.Success(categories);

        }
    }
}