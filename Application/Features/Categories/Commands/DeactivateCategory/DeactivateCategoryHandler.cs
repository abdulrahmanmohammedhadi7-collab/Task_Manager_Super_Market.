using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentValidation;
using MediatR;

namespace Application.Features.Categories.Commands.DeactivateCategory;

public class DeactivateCategoryHandler : IRequestHandler<DeactivateCategoryCommand, Result<bool>>
{
    private readonly ICategoryRepository _categoryRepo;
    private readonly ICurrentUserService _currentUserService;
    private readonly IProductRepository _productRepository;
    private readonly ICategoryCacheService _CategoryCache;
    private readonly IDateTimeProvider _dateTime;
    private readonly IUnitOfWork _unitOfWork;




    public DeactivateCategoryHandler(
        ICategoryRepository repository, IProductRepository productRepository,
        ICurrentUserService currentUserService, ICategoryCacheService categoryCache,
        IDateTimeProvider dateTime, IUnitOfWork unitOfWork)
    {
        _categoryRepo = repository;
        _currentUserService = currentUserService;
        _productRepository = productRepository;
        _CategoryCache = categoryCache;
        _dateTime = dateTime;
        _unitOfWork = unitOfWork;
    }
    public async Task<Result<bool>> Handle(DeactivateCategoryCommand request, CancellationToken cancellationToken)
    {

        int adminId = _currentUserService.UserId;
        if (adminId <= 0)
            return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

        var category = await _categoryRepo.GetByIdAsync(request.CategoryId);

        if (category == null)
            return Result<bool>.Failure("القسم غير موجود.", 404);

        if (!category.IsActive)
        {
            return Result<bool>.SuccessWithNote(
                true, wasAlreadyInState: true, message: "القسم معطل مسبقاً.");
        }

        // 🌟 1. نجلب كل شجرة هذا القسم هو وأبناؤه وأحفاده(IDs)
        var allDescendantIds = await _categoryRepo.GetAllDescendantCategoryIdsAsync(request.CategoryId);

        // 🌟 2. الفحص المطلق: هل يوجد "أي" منتج نشط في أي قسم من هذه الشجرة؟
        bool hasActiveProductsInTree = await _productRepository.HasActiveProductsInCategoryAsync(allDescendantIds);

        if (hasActiveProductsInTree)
        {
            return Result<bool>.Failure("لا يمكن تعطيل هذا القسم لوجود منتجات نشطة فيه أو في أحد فروعه. الرجاء نقل أو تعطيل المنتجات أولاً.");
        }

        // 3. تعطيل القسم وكل أبنائه الفعالين دفعة واحدة
        var categoriesToDeactivate = await _categoryRepo.GetCategoriesByIdsAsync(allDescendantIds, trackChanges: true);
        DateTime now = _dateTime.Now;

        foreach (var cat in categoriesToDeactivate.Where(c => c.IsActive))
        {
            cat.IsActive = false;
            cat.DeactivatedByUserId = adminId;
            cat.DeactivatedDate = now;
            cat.LastModified = now;
            cat.UserModified = adminId;
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _CategoryCache.ClearCache();

        return Result<bool>.Success(true, 200, "تم تعطيل القسم وفروعه بنجاح.");
    }
}