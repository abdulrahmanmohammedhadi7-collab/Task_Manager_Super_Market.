using Application.Common.Models;
using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using MediatR;

namespace Application.Features.Categories.Queries.GetCategoryById;

public class GetCategoryByIdHandler : IRequestHandler<GetCategoryByIdQuery, Result<CategoryDetailsDto>>
{
    private readonly IGenericRepository<Category> _repository;

    public GetCategoryByIdHandler(IGenericRepository<Category> repository)
    {
        _repository = repository;
    }

    public async Task<Result<CategoryDetailsDto>> Handle(GetCategoryByIdQuery request, CancellationToken cancellationToken)
    {
        var category = await _repository.GetAsync(
          predicate:  x => x.CategoryId == request.Id, 

          selector : u => new CategoryDetailsDto
          {
              CategoryId = u.CategoryId,
              Name = u.Name,
              ParentCategoryId = u.ParentCategoryId,
              IsActive = u.IsActive,

              CreatedAt = u.CreatedAt,
              CreatedBy = u.CreatedBy,

              LastModified = u.LastModified,
              UserModified = u.UserModified,

              DeactivatedByUserId = u.DeactivatedByUserId,
              DeactivatedDate = u.DeactivatedDate
          });

        if (category is null)
            return Result<CategoryDetailsDto>.Failure("القسم غير موجود.", 404);

        return Result<CategoryDetailsDto>.Success(category);
    }
}