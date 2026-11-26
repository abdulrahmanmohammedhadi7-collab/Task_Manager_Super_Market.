using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;


namespace Application.Features.Categories.Commands.ReactiveCategory
{
    public class ReactivateCategoryHandler : IRequestHandler<ReactivateCategoryCommand, Result<bool>>
    {
        private readonly ICategoryRepository _repository;
        private readonly ICurrentUserService _currentUserService;
        private readonly ICategoryCacheService _CategoryCache;
        private readonly IProductRepository _productRepo;
        private readonly IDateTimeProvider _dateTime;




        public ReactivateCategoryHandler(
            ICategoryRepository repository, ICurrentUserService currentUserService,
            ICategoryCacheService categoryCache, IProductRepository productRepo, IDateTimeProvider dateTime)
        {
            _repository = repository;
            _currentUserService = currentUserService;
            _CategoryCache = categoryCache;
            _productRepo = productRepo;
            _dateTime = dateTime;
        }
        public async Task<Result<bool>> Handle(ReactivateCategoryCommand request, CancellationToken cancellationToken)
        {

            int adminId = _currentUserService.UserId;
            if (adminId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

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


            bool parentHasProducts = await _productRepo.AnyAsync(
                p => p.CategoryId == category.ParentCategoryId!.Value && p.IsActive);

            if (parentHasProducts)
                return Result<bool>.Failure(
                    "لا يمكن إعادة تفعيل هذا القسم الفرعي لأن القسم الأب يحتوي الآن على منتجات نشطة.", 409);
        

            category.IsActive = true;
            category.DeactivatedByUserId = null;
            category.DeactivatedDate = null;

            category.LastModified = DateTime.UtcNow;
            category.UserModified = _currentUserService.UserId;

            await _repository.SaveChangesAsync();

            _CategoryCache.ClearCache();    

            return Result<bool>.Success(true);
        }
    }
}