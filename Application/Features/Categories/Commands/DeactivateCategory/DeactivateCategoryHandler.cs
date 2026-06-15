using Application.DTOs;
using Application.Exceptions;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using System.ComponentModel.DataAnnotations;

namespace Application.Features.Categories.Commands.DeactivateCategory;

public class DeactivateCategoryHandler : IRequestHandler<DeactivateCategoryCommand, ActionResponse>
{
    private readonly ICategoryRepository _repository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IProductRepository _productRepository;

    public DeactivateCategoryHandler(ICategoryRepository repository, IProductRepository productRepository, ICurrentUserService currentUserService)
    {
        _repository = repository;
        _currentUserService = currentUserService;
        _productRepository = productRepository;
    }
    public async Task<ActionResponse> Handle(DeactivateCategoryCommand request, CancellationToken cancellationToken)
    {
        var category = await _repository.GetByIdAsync(request.CategoryId);

        if (category == null)
            throw new NotFoundException(nameof(Category), request.CategoryId);

        if (!category.IsActive)
        {

            return new ActionResponse
            {
                Success = true,
                WasAlreadyInRequestedState = true,
                Message = "القسم معطل مسبقا"
            };
        }

        // 🌟 1. نجلب كل شجرة هذا القسم هو وأبناؤه وأحفاده
        var allTreeIds = await _repository.GetAllDescendantCategoryIdsAsync(request.CategoryId);

        // 🌟 2. الفحص المطلق: هل يوجد "أي" منتج نشط في أي قسم من هذه الشجرة؟
        bool hasActiveProductsInTree = await _productRepository.HasActiveProductsInCategoryAsync(allTreeIds);

        if (hasActiveProductsInTree)
        {
            throw new BadRequestException(
                "لا يمكن تعطيل هذا القسم لوجود منتجات نشطة فيه أو في أحد فروعه. الرجاء نقل أو تعطيل المنتجات أولاً."
            );
        }

        int currentUserId = _currentUserService.UserId;
        DateTime now = DateTime.UtcNow;

        // 🌟 التصحيح 1: نجلب كل الأقسام الموجودة في الشجرة (والتي لا تزال مفعلة) دفعة واحدة لتعطيلها
        // نستثني القسم الرئيسي لأننا سنعطله في الأسفل
        var activeDescendantsIds = allTreeIds.Where(id => id != category.CategoryId).ToList();

        if (activeDescendantsIds.Any())
        {
            // استخدم الدالة الجديدة التي تجلب قائمة أقسام بناءً على IDs، مع تفعيل المراقبة
            var descendantsToDeactivate = await _repository.GetCategoriesByIdsAsync(activeDescendantsIds, trackChanges: true);

            foreach (var descendant in descendantsToDeactivate.Where(c => c.IsActive))
            {
                descendant.IsActive = false;
                descendant.DeactivatedByUserId = currentUserId;
                descendant.DeactivatedDate = now;
                descendant.LastModified = now;
                descendant.UserModified = currentUserId;
            }
        }
        // 2. تعطيل القسم نفسه
        category.IsActive = false;
        category.DeactivatedByUserId = currentUserId;
        category.DeactivatedDate = DateTime.UtcNow;
        category.LastModified = DateTime.UtcNow;
        category.UserModified = currentUserId;

        await _repository.UpdateAsync(category);
        await _repository.SaveChangesAsync();


        return new ActionResponse
        {
            Success = true,
            WasAlreadyInRequestedState = false,
            Message = "تم تعطيل القسم مع فروعه ان وجدت بنجاح"
        };
    }
}