using Application.Common.Models;
using Application.DTOs.Categories;
using Application.Features.Categories.Queries.GetActiveSubCategories;
using Application.Interfaces.Persistence;
using MediatR;

namespace Application.Features.Categories.Queries.GetSubCategories
{
    public class GetActiveSubCategoriesHandler : IRequestHandler<GetActiveSubCategoriesQuery, Result<IReadOnlyList<CategorySummaryDto>>>
    {
        private readonly ICategoryRepository _repository;
        public GetActiveSubCategoriesHandler(ICategoryRepository repository) => _repository = repository;

        public async Task<Result<IReadOnlyList<CategorySummaryDto>>> Handle(GetActiveSubCategoriesQuery request, CancellationToken cancellationToken)
        {
            if (request.ParentId <= 0)
            {
                return Result<IReadOnlyList<CategorySummaryDto>>.Failure("يجب أن يكون معرّف العنصر الأب (ParentId) أكبر من صفر..", 400);
            }
            var subCategories = await _repository.GetAllAsync(
                   selector: c => new CategorySummaryDto(
                             c.CategoryId,
                             c.Name,
                             c.ParentCategoryId),
                   predicate: u => u.ParentCategoryId == request.ParentId
                           && u.IsActive == true
);

            return Result<IReadOnlyList<CategorySummaryDto>>.Success(subCategories);

        }
    }
}