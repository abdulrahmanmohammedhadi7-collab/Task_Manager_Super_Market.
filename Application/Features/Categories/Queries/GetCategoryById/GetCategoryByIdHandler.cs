using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using MediatR;
using Application.Exceptions;

namespace Application.Features.Categories.Queries.GetCategoryById;

public class GetCategoryByIdHandler : IRequestHandler<GetCategoryByIdQuery, CategoryDetailsDto>
{
    private readonly IGenericRepository<Category> _repository;

    public GetCategoryByIdHandler(IGenericRepository<Category> repository)
    {
        _repository = repository;
    }

    public async Task<CategoryDetailsDto> Handle(GetCategoryByIdQuery request, CancellationToken cancellationToken)
    {
        var category = await _repository.GetAsync(x => x.CategoryId == request.Id);

        if (category is null)
            throw new NotFoundException(nameof(Category), request.Id);

        return new CategoryDetailsDto
        {
            CategoryId = category.CategoryId,
            Name = category.Name,
            ParentCategoryId = category.ParentCategoryId,
            IsActive = category.IsActive,

            CreatedAt = category.CreatedAt,
            CreatedBy = category.CreatedBy,

            LastModified = category.LastModified,
            UserModified = category.UserModified,

            DeactivatedByUserId = category.DeactivatedByUserId,
            DeactivatedDate = category.DeactivatedDate
        };
    }
}