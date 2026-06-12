using Application.Exceptions;
using Application.Interfaces;
using Domain.Entities;
using FluentValidation;
using FluentValidation.Results;
using MediatR;

namespace Application.Features.Categories.Commands.CreateCategory;


public class CreateCategoryHandler : IRequestHandler<CreateCategoryCommand, int>
{
    private readonly ICategoryRepository _repository;
    private readonly ICurrentUserService _currentUserService; 


    public CreateCategoryHandler(ICategoryRepository repository, ICurrentUserService currentUserService)
    {
        _repository = repository;
        _currentUserService = currentUserService;
    }

    public async Task<int> Handle(CreateCategoryCommand request, CancellationToken cancellationToken)
    {
        if (request.ParentCategoryId.HasValue)
        {
            bool isParentActive = await _repository.AnyAsync( c => c.CategoryId == request.ParentCategoryId.Value && c.IsActive);

            if (!isParentActive)
            {
                throw new BadRequestException(
                    "القسم الأب غير موجود أو غير نشط."
                );
            }
        }

        var category = new Category
        {
            Name = request.Name.Trim(),
            ParentCategoryId = request.ParentCategoryId,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = _currentUserService.UserId,
            LastModified = DateTime.UtcNow,
            UserModified = _currentUserService.UserId
        };

        await _repository.AddAsync(category);
        await _repository.SaveChangesAsync();

        return category.CategoryId;
    }
}