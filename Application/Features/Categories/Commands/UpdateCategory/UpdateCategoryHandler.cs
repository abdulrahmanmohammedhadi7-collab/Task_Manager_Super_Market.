using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;

namespace Application.Features.Categories.Commands.UpdateCategory
{
    public class UpdateCategoryCommandHandler : IRequestHandler<UpdateCategoryCommand, Result<bool>>
    {
        private readonly ICategoryRepository _categoryRepo;
        private readonly ICurrentUserService _currentUserService;
        private readonly ICategoryCacheService _CategoryCache;
        private readonly IDateTimeProvider _dateTime;
        private readonly IProductRepository _productRepo;



        public UpdateCategoryCommandHandler(
            ICategoryRepository categoryRepository, ICurrentUserService currentUserService,
            ICategoryCacheService categoryCache, IDateTimeProvider dateTime, IProductRepository productRepo)
        {
            _categoryRepo = categoryRepository;
            _currentUserService = currentUserService;
            _CategoryCache = categoryCache;
            _dateTime = dateTime;
            _productRepo = productRepo;
        }

        public async Task<Result<bool>> Handle(UpdateCategoryCommand request, CancellationToken cancellationToken)
        {
            int adminId = _currentUserService.UserId;
            if (adminId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var category = await _categoryRepo.GetByIdAsync(request.CategoryId);

            if (category == null)
                return Result<bool>.Failure("القسم غير موجود.", 404);

            if (!category.IsActive)
            {
                return Result<bool>.Failure("لا يمكن تعديل القسم لأنه غير نشط.");
            }

            if (request.ParentCategoryId.HasValue && request.ParentCategoryId != category.ParentCategoryId)
            {
                var allNodes = await _categoryRepo.GetAllAsync(
                    selector: c => new { c.CategoryId, c.ParentCategoryId, c.IsActive });

                var map = allNodes.ToDictionary(c => c.CategoryId);

                if (!map.TryGetValue(request.ParentCategoryId.Value, out var parentNode) || !parentNode.IsActive)
                    return Result<bool>.Failure("القسم الأب المحدد غير موجود أو معطّل.", 400);

                // منع تكوين حلقة دائرية في الشجرة
                int? cursor = request.ParentCategoryId;
                var visited = new HashSet<int>();
                while (cursor.HasValue && visited.Add(cursor.Value) && map.TryGetValue(cursor.Value, out var node))
                {
                    if (cursor.Value == category.CategoryId)
                        return Result<bool>.Failure("لا يمكن نقل القسم تحت أحد أبنائه (حلقة دائرية في الشجرة).", 400);

                    cursor = node.ParentCategoryId;
                }

                // منع ربط قسم تحت أب يحتوي على منتجات نشطة
                bool newParentHasProducts = await _productRepo.AnyAsync(
                    p => p.CategoryId == request.ParentCategoryId.Value && p.IsActive);

                if (newParentHasProducts)
                    return Result<bool>.Failure(
                        "القسم الأب المختار يحتوي على منتجات نشطة ولا يمكن إضافة قسم فرعي تحته.", 409);
            }

            category.Name = request.Name.Trim();
            category.ParentCategoryId = request.ParentCategoryId;
            category.LastModified = _dateTime.Now;
            category.UserModified = adminId;

            await _categoryRepo.SaveChangesAsync();

            _CategoryCache.ClearCache();

            return Result<bool>.Success(true, 200, "تم تعديل بيانات القسم بنجاح.");
        }
    }
}

      