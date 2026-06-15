using Application.DTOs;
using Application.Exceptions;
using Application.Interfaces;
using Domain.Entities;
using FluentValidation;
using FluentValidation.Results;
using MediatR;


namespace Application.Features.Categories.Commands.ReactiveCategory
{
    public class ReactivateCategoryHandler : IRequestHandler<ReactivateCategoryCommand, ActionResponse>
    {
        private readonly ICategoryRepository _repository;
        private readonly ICurrentUserService _currentUserService;

        public ReactivateCategoryHandler(ICategoryRepository repository, ICurrentUserService currentUserService)
        {
            _repository = repository;
            _currentUserService = currentUserService;
        }
        public async Task<ActionResponse> Handle(ReactivateCategoryCommand request, CancellationToken cancellationToken)
        {
            var category = await _repository.GetByIdAsync(request.CategoryId);

            if (category == null)
                throw new NotFoundException(nameof(Category), request.CategoryId);

            if (category.IsActive == true)
            {

                return new ActionResponse
                {
                    Success = true,
                    WasAlreadyInRequestedState = true,
                    Message = "القسم مفعل مسبقا"
                };
            }

            // 🌟  هل القسم يمتلك أباً؟ إذا نعم، يجب أن نتأكد أن الأب مفعل
            if (category.ParentCategoryId.HasValue)
            {
                var parentCategory = await _repository.GetByIdAsync(category.ParentCategoryId.Value);

                if (parentCategory == null)
                {
                    throw new NotFoundException(
                       nameof(Category),
                        "القسم الأساسي غير موجود."
                    );
                }

                if (!parentCategory.IsActive)
                {
                    throw new BadRequestException(
                        $"لا يمكن تفعيل هذا القسم لأن قسمه الأساسي معطل. قم بتفعيل القسم الأساسي أولاً."
                    );
                }
            }

            category.IsActive = true;
            category.DeactivatedByUserId = null;
            category.DeactivatedDate = null;

            category.LastModified = DateTime.UtcNow;
            category.UserModified = _currentUserService.UserId;

            await _repository.UpdateAsync(category);
            await _repository.SaveChangesAsync();


            return new ActionResponse
            {
                Success = true,
                WasAlreadyInRequestedState = false,
                Message = "تم اعادة تفعيل القسم بنجاح"
            };
        }
    }
}