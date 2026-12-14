using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;

namespace Application.Features.Promotions.Commands.ReactivatePromotion
{
    public class ReactivatePromotionCommandHandler : IRequestHandler<ReactivatePromotionCommand, Result<bool>>
    {
        private readonly IGenericRepository<Promotion> _promoRepo;
        private readonly IGenericRepository<PromoType> _promoTypeRepo;
        private readonly IGenericRepository<PromotionTarget> _targetRepo;
        private readonly IPromotionCacheService _promoCache;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;

        public ReactivatePromotionCommandHandler(
            IGenericRepository<Promotion> promoRepo,
            IGenericRepository<PromoType> promoTypeRepo,
            IGenericRepository<PromotionTarget> targetRepo,
            IPromotionCacheService promoCache,
            IDateTimeProvider dateTime,
            ICurrentUserService user)
        {
            _promoRepo = promoRepo;
            _promoTypeRepo = promoTypeRepo;
            _targetRepo = targetRepo;
            _promoCache = promoCache;
            _dateTime = dateTime;
            _user = user;
        }

        public async Task<Result<bool>> Handle(ReactivatePromotionCommand request, CancellationToken cancellationToken)
        {
            int userId = _user.UserId;
            if (userId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var promotion = await _promoRepo.GetTrackedAsync(p => p.PromoId == request.PromoId);

            if (promotion == null)
                return Result<bool>.Failure("العرض الترويجي المطلوب غير موجود.", 404);

            if (promotion.IsActive)
                return Result<bool>.Failure("العرض الترويجي مفعّل بالفعل.", 409);

            bool isTypeActive = await _promoTypeRepo.AnyAsync(pt => pt.PromoTypeId == promotion.PromoTypeId && pt.IsActive);
            if (!isTypeActive)
                return Result<bool>.Failure("لا يمكن تفعيل العرض لأن نوع العرض المرتبط به معطّل حالياً.", 400);

            bool isTargetActive = await _targetRepo.AnyAsync(t => t.TargetId == promotion.TargetId && t.IsActive);
            if (!isTargetActive)
                return Result<bool>.Failure("لا يمكن تفعيل العرض لأن نطاق الاستهداف المرتبط به معطّل حالياً.", 400);

            DateTime now = _dateTime.Now;

            promotion.IsActive = true;
            promotion.DeactivatedByUserId = null;
            promotion.DeactivatedDate = null;
            promotion.LastModified = now;
            promotion.UserModified = _user.UserId;

            await _promoRepo.SaveChangesAsync();

            _promoCache.ClearCache();

            string msg = promotion.EndDate < now
                ? "تم تفعيل العرض بنجاح، لكن تنبيه: تاريخ نهايته قد انتهى بالفعل؛ يرجى تمديد تاريخ النهاية ليعمل عند الكاشير."
                : "تم إعادة تفعيل العرض الترويجي بنجاح.";

            return Result<bool>.Success(true, 200, msg);
        }
    }
}
