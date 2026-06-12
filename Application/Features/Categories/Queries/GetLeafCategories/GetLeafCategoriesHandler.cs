using Application.DTOs;
using Application.Interfaces;
using MediatR;

namespace Application.Features.Categories.Queries.GetLeafCategories;

public class GetLeafCategoriesHandler : IRequestHandler<GetLeafCategoriesQuery, IReadOnlyList<CategorySummaryDto>>
{
    private readonly ICategoryRepository _repository;

    public GetLeafCategoriesHandler(ICategoryRepository repository)
    {
        _repository = repository;
    }

    public async Task<IReadOnlyList<CategorySummaryDto>> Handle(GetLeafCategoriesQuery request, CancellationToken cancellationToken)
    {
        var leafCategories = await _repository.GetLeafCategoriesAsync();

        return leafCategories.Select(c => new CategorySummaryDto
        {
            CategoryId = c.CategoryId,
            Name = c.Name,
            ParentCategoryId = c.ParentCategoryId
        }).ToList();
    }
}