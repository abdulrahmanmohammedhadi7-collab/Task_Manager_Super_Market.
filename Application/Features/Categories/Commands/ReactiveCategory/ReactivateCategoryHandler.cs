using Application.Common.Models;
using Application.Interfaces;
using MediatR;


namespace Application.Features.Categories.Commands.ReactiveCategory
{
    public class ReactivateCategoryHandler : IRequestHandler<ReactivateCategoryCommand, Result<bool>>
    {
        private readonly ICategoryRepository _repository;
        private readonly ICurrentUserService _currentUserService;

        public ReactivateCategoryHandler(ICategoryRepository repository, ICurrentUserService currentUserService)
        {
            _repository = repository;
            _currentUserService = currentUserService;
        }
        public async Task<Result<bool>> Handle(ReactivateCategoryCommand request, CancellationToken cancellationToken)
        {
            var category = await _repository.GetByIdAsync(request.CategoryId);

            if (category == null)
                return Result<bool>.Failure("لا يمكن تفعيل القسم لانه غير موجود", 404);

            if (category.IsActive == true)
            {
                return Result<bool>.SuccessWithNote(true, wasAlreadyInState : true, "القسم مفعل مسبقا");

            }

            // 🌟  هل القسم يمتلك أباً؟ إذا نعم، يجب أن نتأكد أن الأب مفعل
            if (category.ParentCategoryId.HasValue)
            {
                bool isParentActive = await _repository.AnyAsync(c =>
                    c.CategoryId == category.ParentCategoryId.Value && c.IsActive == true);

                if (!isParentActive)
                {
                    return Result<bool>.Failure("لا يمكن تفعيل هذا القسم لأن قسمه الأساسي غير موجود أو معطل. قم بتفعيله أولاً.");
                }
            }

            category.IsActive = true;
            category.DeactivatedByUserId = null;
            category.DeactivatedDate = null;

            category.LastModified = DateTime.UtcNow;
            category.UserModified = _currentUserService.UserId;

            await _repository.SaveChangesAsync();

            return Result<bool>.Success(true);
        }
    }
}