using Application.Common.Models;
using Application.DTOs.Categories;
using Application.Interfaces.Persistence;
using MediatR;

namespace Application.Features.Categories.Queries.GetLeafCategories;

public class GetLeafCategoriesHandler : IRequestHandler<GetLeafCategoriesQuery, Result<IReadOnlyList<CategorySummaryDto>>>
{
    private readonly ICategoryRepository _repository;

    public GetLeafCategoriesHandler(ICategoryRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<IReadOnlyList<CategorySummaryDto>>> Handle(GetLeafCategoriesQuery request, CancellationToken cancellationToken)
    {
        var leafCategories = await _repository.GetLeafCategoriesAsync();


        return Result<IReadOnlyList<CategorySummaryDto>>.Success(leafCategories);

    }
}