using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;

namespace Application.Features.Categories.Commands.CreateCategory;


public class CreateCategoryHandler : IRequestHandler<CreateCategoryCommand, Result<int>>
{
    private readonly ICategoryRepository _repository;
    private readonly ICurrentUserService _currentUserService; 
    private readonly ICategoryCacheService _categoryCache;
    private readonly IDateTimeProvider _dateTime;
    private readonly IProductRepository _productRepo;



    public CreateCategoryHandler(
        ICategoryRepository repository, ICurrentUserService currentUserService,
        ICategoryCacheService categoryCache, IDateTimeProvider dateTime, IProductRepository productRepo)
    {
        _repository = repository;
        _currentUserService = currentUserService;
        _categoryCache = categoryCache;
        _dateTime = dateTime;
        _productRepo = productRepo;
    }

    public async Task<Result<int>> Handle(CreateCategoryCommand request, CancellationToken cancellationToken)
    {

        int adminId = _currentUserService.UserId;
        if (adminId <= 0)
            return Result<int>.Failure("بيانات المستخدم غير صالحة.", 401);



        if (request.ParentCategoryId.HasValue)
        {
            bool parentActive = await _repository.AnyAsync(
                c => c.CategoryId == request.ParentCategoryId.Value && c.IsActive);

            if (!parentActive)
                return Result<int>.Failure("القسم الأب المحدد غير موجود أو معطّل.", 400);

            // حماية قاعدة Leaf Category: منع إضافة قسم فرعي تحت قسم مربوط به منتجات فعالة!
            bool parentHasProducts = await _productRepo.AnyAsync(
                p => p.CategoryId == request.ParentCategoryId.Value && p.IsActive);

            if (parentHasProducts)
                return Result<int>.Failure(
                    "لا يمكن إضافة قسم فرعي تحت قسم يحتوي على منتجات نشطة؛ انقل المنتجات أولاً لكي لا يفقد القسم حالته النهائية.", 409);
        }

        DateTime now = _dateTime.Now;


        var category = new Category
        {
            Name = request.Name.Trim(),
            ParentCategoryId = request.ParentCategoryId,
            IsActive = true,
            CreatedAt = now,
            CreatedBy = adminId,
            LastModified = now,
            UserModified = adminId
        };

        await _repository.AddAsync(category);
        await _repository.SaveChangesAsync();

        _categoryCache.ClearCache();

        return Result<int>.Success(category.CategoryId,201);
    }
}