using Application.Common.Models;
using Application.Interfaces;
using Domain.Entities;
using MediatR;

namespace Application.Features.Categories.Commands.UpdateCategory
{
    public class UpdateCategoryCommandHandler : IRequestHandler<UpdateCategoryCommand, Result<bool>>
    {
        private readonly ICategoryRepository _categoryRepository;
        private readonly ICurrentUserService _currentUserService;

        public UpdateCategoryCommandHandler(ICategoryRepository categoryRepository, ICurrentUserService currentUserService)
        {
            _categoryRepository = categoryRepository;
            _currentUserService = currentUserService;
        }

        public async Task<Result<bool>> Handle(UpdateCategoryCommand request, CancellationToken cancellationToken)
        {

            var category = await _categoryRepository.GetByIdAsync(request.CategoryId);

            if (category == null)
                return Result<bool>.Failure("القسم غير موجود.", 404);

            if (!category.IsActive)
            {
                return Result<bool>.Failure( "لا يمكن تعديل القسم لأنه غير نشط.");
            }

            // 🌟 1. منع المرجع الدائري (Circular Reference Guard)
            if (request.ParentCategoryId.HasValue && request.ParentCategoryId != category.ParentCategoryId)
            {
              
                if (request.ParentCategoryId.Value == request.CategoryId)
                {
                    return Result<bool>.Failure("لا يمكن للقسم أن يكون أباً لنفسه.");
                }

                // يجب أن نتاكد أن الأب החדש الذي اخترناه (موجود + نشط)
                bool isParentActive = await _categoryRepository.AnyAsync(c => c.CategoryId == request.ParentCategoryId.Value && c.IsActive == true);

                if (!isParentActive)
                {
                    return Result<bool>.Failure("القسم الأب الجديد الذي اخترته غير موجود أو مُعطل.",404);
                }

                // 🚀  نجلب كل أبناء وأحفاد هذا القسم
                var allDescendantsIds = await _categoryRepository.GetAllDescendantCategoryIdsAsync(request.CategoryId);

                // هل الأب الجديد الذي اختاره المدير موجود في قائمة أبنائه أو أحفاده؟
                if (allDescendantsIds.Contains(request.ParentCategoryId.Value))
                    return Result<bool>.Failure("مرجع دائري مرفوض! لا يمكن جعل أحد التصنيفات الفرعية أباً لهذا التصنيف.");
            }


            // 2. تحديث البيانات الأساسية
            category.Name = request.Name.Trim();
            category.ParentCategoryId = request.ParentCategoryId;

            category.LastModified = DateTime.UtcNow;
            category.UserModified = _currentUserService.UserId;

            await _categoryRepository.SaveChangesAsync();

            return Result<bool>.Success(true);

        }
    }
}
