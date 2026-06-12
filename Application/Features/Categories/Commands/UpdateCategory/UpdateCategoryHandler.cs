using Application.Exceptions; 
using Application.Interfaces;
using Domain.Entities;
using MediatR;
using FluentValidation;
using FluentValidation.Results;

namespace Application.Features.Categories.Commands.UpdateCategory
{
    public class UpdateCategoryCommandHandler : IRequestHandler<UpdateCategoryCommand, bool>
    {
        private readonly ICategoryRepository _categoryRepository;
        private readonly ICurrentUserService _currentUserService;

        public UpdateCategoryCommandHandler(ICategoryRepository categoryRepository, ICurrentUserService currentUserService)
        {
            _categoryRepository = categoryRepository;
            _currentUserService = currentUserService;
        }

        public async Task<bool> Handle(UpdateCategoryCommand request, CancellationToken cancellationToken)
        {

            var category = await _categoryRepository.GetByIdAsync(request.CategoryId);

            if (category == null)
            {
                throw new NotFoundException(nameof(Category), request.CategoryId);
            }

            if (!category.IsActive)
            {
                throw new BadRequestException(
                    "لا يمكن تعديل القسم لأنه غير نشط."
                );
            }

            // 🌟 1. منع المرجع الدائري (Circular Reference Guard)
            if (request.ParentCategoryId.HasValue && request.ParentCategoryId != category.ParentCategoryId)
            {
                // نمنع أن يكون الأب هو نفس القسم (تم פحصها في الـ Validator سابقاً، لكن للتأكيد)

                if (request.ParentCategoryId.Value == request.CategoryId)
                {
                    throw new BadRequestException("لا يمكن للقسم أن يكون أباً لنفسه.");
                }
                // 🚀  نجلب كل أبناء وأحفاد هذا القسم
                var allDescendantsIds = await _categoryRepository.GetAllDescendantCategoryIdsAsync(request.CategoryId);

                // هل الأب الجديد الذي اختاره المدير موجود في قائمة أبنائه أو أحفاده؟
                if (allDescendantsIds.Contains(request.ParentCategoryId.Value))
                {
                    throw new BadRequestException("مرجع دائري مرفوض! لا يمكن جعل أحد الأقسام الفرعية التابعة لهذا القسم أباً له.");
                }
            }


            // 2. تحديث البيانات الأساسية
            category.Name = request.Name.Trim();
            category.ParentCategoryId = request.ParentCategoryId;

            category.LastModified = DateTime.UtcNow;
            category.UserModified = _currentUserService.UserId;

            await _categoryRepository.UpdateAsync(category);
            await _categoryRepository.SaveChangesAsync();

            return true;
        }
    }
}
