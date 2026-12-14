using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Promotions.PormotionItems.Command.DeactivatePromotionItem
{
    public class DeactivatePromotionItemCommandHandler : IRequestHandler<DeactivatePromotionItemCommand, Result<bool>>
    {
        private readonly IGenericRepository<PromotionItem> _itemRepo;
        private readonly IPromotionCacheService _promoCache;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;

        public DeactivatePromotionItemCommandHandler(
            IGenericRepository<PromotionItem> itemRepo,
            IPromotionCacheService promoCache,
            IDateTimeProvider dateTime,
            ICurrentUserService user)
        {
            _itemRepo = itemRepo;
            _promoCache = promoCache;
            _dateTime = dateTime;
            _user = user;
        }

        public async Task<Result<bool>> Handle(DeactivatePromotionItemCommand request, CancellationToken cancellationToken)
        {
            int userId = _user.UserId;
            if (userId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var item = await _itemRepo.GetTrackedAsync(i => i.PromoItemID == request.PromoItemId);

            if (item == null)
                return Result<bool>.Failure("عنصر العرض المطلوب غير موجود.", 404);

            if (!item.IsActive)
                return Result<bool>.Failure("عنصر العرض معطّل مسبقاً.", 409);

            // حماية منطقية: منع إزالة آخر صنف/قسم فعال في العرض
            bool hasAnotherActiveItem = await _itemRepo.AnyAsync(
                i => i.PromoID == item.PromoID && i.PromoItemID != item.PromoItemID && i.IsActive);

            if (!hasAnotherActiveItem)
            {
                return Result<bool>.Failure(
                    "لا يمكن إزالة العنصر الفعال الوحيد في العرض؛ أضف عنصراً بديلاً أولاً أو قم بتعطيل العرض بالكامل.", 409);
            }

            DateTime now = _dateTime.Now;

            item.IsActive = false;
            item.DeactivatedByUserID = _user.UserId;
            item.DeactivatedDate = now;
            item.LastModified = now;
            item.UserModified = _user.UserId;

            await _itemRepo.SaveChangesAsync();
            _promoCache.ClearCache();

            return Result<bool>.Success(true, 200, "تم إزالة العنصر من العرض بنجاح.");
        }
    }
}
