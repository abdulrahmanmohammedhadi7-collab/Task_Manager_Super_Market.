using Application.Common.Models;
using Application.DTOs.Categories;
using Application.Interfaces.Persistence;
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
         if(request.Id <= 0)
            return Result<CategoryDetailsDto>.Failure("معرف القسم غير صالح.", 400);

        var category = await _repository.GetAsync(
          predicate: x => x.CategoryId == request.Id,

        selector: u => new CategoryDetailsDto(
                  u.CategoryId,
                  u.Name,
                  u.ParentCategoryId,
                  u.IsActive,
                  u.CreatedAt,
                  u.CreatedBy,
                  u.LastModified,
                  u.UserModified,
                  u.DeactivatedByUserId,
                  u.DeactivatedDate));

        if (category is null)
            return Result<CategoryDetailsDto>.Failure("القسم غير موجود.", 404);

        return Result<CategoryDetailsDto>.Success(category);
    }
}