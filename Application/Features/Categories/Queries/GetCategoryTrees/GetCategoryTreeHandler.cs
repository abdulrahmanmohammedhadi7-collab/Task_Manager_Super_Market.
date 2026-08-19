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
        return await _repository.GetCategoryTreeAsync();
    }

}