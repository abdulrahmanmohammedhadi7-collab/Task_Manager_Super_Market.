using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using MediatR;

namespace Application.Features.Categories.Queries.GetCategoryTrees;

public class GetCategoryTreeHandler : IRequestHandler<GetCategoryTreeQuery, IReadOnlyList<CategoryTreeDto>>
{
    private readonly ICategoryRepository _repository;

    public GetCategoryTreeHandler(ICategoryRepository repository)
    {
        _repository = repository;
    }

    public async Task<IReadOnlyList<CategoryTreeDto>> Handle(GetCategoryTreeQuery request, CancellationToken cancellationToken)
    {
        var roots = await _repository.GetCategoryTreeAsync();

        return roots.Select(MapToTreeDto).ToList();
    }

    private CategoryTreeDto MapToTreeDto(Category category)
    {
        return new CategoryTreeDto
        {
            CategoryId = category.CategoryId,
            Name = category.Name,
            IsActive = category.IsActive,
            SubCategories = category.InverseParentCategory
                .Select(MapToTreeDto)
                .ToList()
        };
    }
}