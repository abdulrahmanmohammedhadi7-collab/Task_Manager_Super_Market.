using Application.DTOs;
using Application.Interfaces;
using MediatR;


namespace Application.Features.Categories.Queries.GetDeactivatedCategories
{
    public class GetDeactivatedCategoriesHandler : IRequestHandler<GetDeactivatedCategoriesQuery, IReadOnlyList<CategorySummaryDto>>
    {
        private readonly ICategoryRepository _repository;
        public GetDeactivatedCategoriesHandler(ICategoryRepository repository) => _repository = repository;

        public async Task<IReadOnlyList<CategorySummaryDto>> Handle(GetDeactivatedCategoriesQuery request, CancellationToken cancellationToken)
        {
            var categories = await _repository.GetDeactivatedCategoriesAsync();
            return categories.Select(c => new CategorySummaryDto { CategoryId = c.CategoryId, Name = c.Name, ParentCategoryId = c.ParentCategoryId }).ToList();
        }
    }
}
