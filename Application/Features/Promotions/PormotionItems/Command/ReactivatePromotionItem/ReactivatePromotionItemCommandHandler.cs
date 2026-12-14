

using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;

namespace Application.Features.Promotions.PormotionItems.Command.ReactivatePromotionItem
{
    public class ReactivatePromotionItemCommandHandler : IRequestHandler<ReactivatePromotionItemCommand, Result<bool>>
    {
        private readonly IGenericRepository<PromotionItem> _itemRepo;
        private readonly IGenericRepository<Promotion> _promoRepo;
        private readonly IGenericRepository<Product> _productRepo;
        private readonly IGenericRepository<Category> _categoryRepo;
        private readonly IPromotionCacheService _promoCache;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;

        public ReactivatePromotionItemCommandHandler(
            IGenericRepository<PromotionItem> itemRepo,
            IGenericRepository<Promotion> promoRepo,
            IGenericRepository<Product> productRepo,
            IGenericRepository<Category> categoryRepo,
            IPromotionCacheService promoCache,
            IDateTimeProvider dateTime,
            ICurrentUserService user)
        {
            _itemRepo = itemRepo;
            _promoRepo = promoRepo;
            _productRepo = productRepo;
            _categoryRepo = categoryRepo;
            _promoCache = promoCache;
            _dateTime = dateTime;
            _user = user;
        }

        public async Task<Result<bool>> Handle(ReactivatePromotionItemCommand request, CancellationToken cancellationToken)
        {
            int userId = _user.UserId;
            if (userId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var item = await _itemRepo.GetTrackedAsync(i => i.PromoItemID == request.PromoItemId);

            if (item == null)
                return Result<bool>.Failure("عنصر العرض المطلوب غير موجود.", 404);

            if (item.IsActive)
                return Result<bool>.Failure("عنصر العرض مفعّل بالفعل.", 409);

            // 1. فحص فعالية العرض الأب
            bool isPromoActive = await _promoRepo.AnyAsync(p => p.PromoId == item.PromoID && p.IsActive);
            if (!isPromoActive)
                return Result<bool>.Failure("لا يمكن تفعيل عنصر تابع لعرض معطّل.", 400);

            // 2. فحص فعالية المنتج أو القسم المرتبط + حماية الفهرس الفريد
            if (item.ProductID.HasValue)
            {
                bool isProductActive = await _productRepo.AnyAsync(p => p.ProductId == item.ProductID.Value && p.IsActive);
                if (!isProductActive)
                    return Result<bool>.Failure("لا يمكن إعادة تفعيل هذا العنصر لأن المنتج المرتبط به معطّل حالياً.", 400);

                bool duplicateActive = await _itemRepo.AnyAsync(
                    i => i.PromoID == item.PromoID && i.PromoItemID != item.PromoItemID && i.ProductID == item.ProductID && i.IsActive);
                if (duplicateActive)
                    return Result<bool>.Failure("هذا المنتج مضاف وفعّال بالفعل في نفس العرض.", 409);
            }
            else if (item.CategoryID.HasValue)
            {
                bool isCategoryActive = await _categoryRepo.AnyAsync(c => c.CategoryId == item.CategoryID.Value && c.IsActive);
                if (!isCategoryActive)
                    return Result<bool>.Failure("لا يمكن إعادة تفعيل هذا العنصر لأن القسم المرتبط به معطّل حالياً.", 400);

                bool duplicateActive = await _itemRepo.AnyAsync(
                    i => i.PromoID == item.PromoID && i.PromoItemID != item.PromoItemID && i.CategoryID == item.CategoryID && i.IsActive);
                if (duplicateActive)
                    return Result<bool>.Failure("هذا القسم مضاف وفعّال بالفعل في نفس العرض.", 409);
            }

            DateTime now = _dateTime.Now;

            item.IsActive = true;
            item.DeactivatedByUserID = null;
            item.DeactivatedDate = null;
            item.LastModified = now;
            item.UserModified = _user.UserId;

             await _itemRepo.SaveChangesAsync();
            
          
            _promoCache.ClearCache();

            return Result<bool>.Success(true, 200, "تم إعادة تفعيل عنصر العرض بنجاح.");
        }
    }
}
