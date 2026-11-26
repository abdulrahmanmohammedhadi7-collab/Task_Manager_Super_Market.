
using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;

namespace Application.Features.Promotions.PormotionItems.Command.AddPromotionItems
{
    public class AddPromotionItemsCommandHandler : IRequestHandler<AddPromotionItemsCommand, Result<int>>
    {
        private readonly IGenericRepository<PromotionItem> _itemRepo;
        private readonly IPromotionRepository _promoRepo;
        private readonly IGenericRepository<Product> _productRepo;
        private readonly IGenericRepository<Category> _categoryRepo;
        private readonly IPromotionCacheService _promoCache;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;

        public AddPromotionItemsCommandHandler(
            IGenericRepository<PromotionItem> itemRepo,
            IPromotionRepository promoRepo,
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

        public async Task<Result<int>> Handle(AddPromotionItemsCommand request, CancellationToken cancellationToken)
        {
            if (_user.UserId <= 0)
                return Result<int>.Failure("بيانات المستخدم غير صالحة.", 401);

            // 1. فحص العرض الأب وجلب نوع الهدف (TargetId)
            var promo = await _promoRepo.GetAsync(
                predicate: p => p.PromoId == request.PromoId,
                selector: p => new { p.IsActive, p.TargetId });

            if (promo == null)
                return Result<int>.Failure("العرض الترويجي غير موجود.", 404);

            if (!promo.IsActive)
                return Result<int>.Failure("لا يمكن إضافة عناصر لعرض معطّل.", 400);

            if (promo.TargetId != PromotionTargetConsts.Product && promo.TargetId != PromotionTargetConsts.Category)
                return Result<int>.Failure("نطاق الاستهداف لهذا العرض لا يدعم إضافة منتجات أو أقسام.", 400);

            var targetIds = request.TargetItemIds.Distinct().ToList();
            bool isProductTarget = promo.TargetId == PromotionTargetConsts.Product;

            // 2. فحص صحة وفعالية كل منتج أو قسم مرسل
            if (isProductTarget)
            {
                var validIds = await _productRepo.GetAllAsync(
                    selector: p => p.ProductId,
                    predicate: p => targetIds.Contains(p.ProductId) && p.IsActive);

                if (validIds.Count != targetIds.Count)
                    return Result<int>.Failure("أحد المنتجات المحددة غير موجود أو معطّل.", 400);
            }
            else
            {
                var validIds = await _categoryRepo.GetAllAsync(
                    selector: c => c.CategoryId,
                    predicate: c => targetIds.Contains(c.CategoryId) && c.IsActive);

                if (validIds.Count != targetIds.Count)
                    return Result<int>.Failure("أحد الأقسام المحددة غير موجود أو معطّل.", 400);
            }

            // 3. جلب السجلات السابقة لنفس العرض والعناصر المطلوبة (سواء الفعالة أو المعطّلة سابقاً)
            var existingItems = await _itemRepo.GetListTrackedAsync(
                i => i.PromoID == request.PromoId
                  && (isProductTarget
                      ? (i.ProductID.HasValue && targetIds.Contains(i.ProductID.Value))
                      : (i.CategoryID.HasValue && targetIds.Contains(i.CategoryID.Value))));

            // منع إضافة عنصر موجود وفعال بالفعل في هذا العرض
            if (existingItems.Any(i => i.IsActive))
            {
                string label = isProductTarget ? "المنتجات" : "الأقسام";
                return Result<int>.Failure($"أحد {label} المحددة مضاف وفعّال بالفعل في هذا العرض.", 409);
            }

            DateTime now = _dateTime.Now;
            int affectedCount = 0;

            foreach (int targetItemId in targetIds)
            {
                // إذا كان موجوداً من قبل ومعطّلاً -> نعيد تفعيله لتجنب تضخم الجدول بصفوف معطلة مكررة!
                var inactiveExisting = existingItems.FirstOrDefault(i =>
                    isProductTarget ? i.ProductID == targetItemId : i.CategoryID == targetItemId);

                if (inactiveExisting != null)
                {
                    inactiveExisting.IsActive = true;
                    inactiveExisting.DeactivatedByUserID = null;
                    inactiveExisting.DeactivatedDate = null;
                    inactiveExisting.LastModified = now;
                    inactiveExisting.UserModified = _user.UserId;
                }
                else
                {
                    var newItem = new PromotionItem
                    {
                        PromoID = request.PromoId,
                        ProductID = isProductTarget ? targetItemId : null,
                        CategoryID = isProductTarget ? null : targetItemId,
                        IsActive = true,
                        CreatedAt = now,
                        CreatedBy = _user.UserId,
                        LastModified = now,
                        UserModified = _user.UserId
                    };
                    await _itemRepo.AddAsync(newItem);
                }

                affectedCount++;
            }

             await _itemRepo.SaveChangesAsync();
           

            _promoCache.ClearCache();

            return Result<int>.Success(affectedCount, 201, $"تمت إضافة {affectedCount} عنصر(عناصر) للعرض الترويجي بنجاح.");
        }
    }
}
