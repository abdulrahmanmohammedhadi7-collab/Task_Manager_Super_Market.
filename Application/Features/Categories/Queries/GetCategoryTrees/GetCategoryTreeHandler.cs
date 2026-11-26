using Application.Common.Models;
using Application.DTOs.Categories;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;

namespace Application.Features.Categories.Queries.GetCategoryTrees;

public class GetCategoryTreeHandler : IRequestHandler<GetCategoryTreeQuery, Result<IReadOnlyList<CategoryTreeDto>>>
{
    private readonly ICategoryRepository _repository;

    public GetCategoryTreeHandler(ICategoryRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<IReadOnlyList<CategoryTreeDto>>> Handle(GetCategoryTreeQuery request, CancellationToken cancellationToken)
    {
        var CatehoryTree = await _repository.GetCategoryTreeAsync();

        return Result<IReadOnlyList<CategoryTreeDto>>.Success(CatehoryTree);
    }

}