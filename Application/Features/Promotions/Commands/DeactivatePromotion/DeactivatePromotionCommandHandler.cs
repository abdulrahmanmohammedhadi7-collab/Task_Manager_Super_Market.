

using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;

namespace Application.Features.Promotions.Commands.DeactivatePromotion
{
    public class DeactivatePromotionCommandHandler : IRequestHandler<DeactivatePromotionCommand, Result<bool>>
    {
        private readonly IGenericRepository<Promotion> _promoRepo;
        private readonly IPromotionCacheService _promoCache;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;

        public DeactivatePromotionCommandHandler(
            IGenericRepository<Promotion> promoRepo,
            IPromotionCacheService promoCache,
            IDateTimeProvider dateTime,
            ICurrentUserService user)
        {
            _promoRepo = promoRepo;
            _promoCache = promoCache;
            _dateTime = dateTime;
            _user = user;
        }

        public async Task<Result<bool>> Handle(DeactivatePromotionCommand request, CancellationToken cancellationToken)
        {
            int userId = _user.UserId;
            if (userId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var promotion = await _promoRepo.GetTrackedAsync(p => p.PromoId == request.PromoId);

            if (promotion == null)
                return Result<bool>.Failure("العرض الترويجي المطلوب غير موجود.", 404);

            if (!promotion.IsActive)
                return Result<bool>.Failure("العرض الترويجي معطّل مسبقاً.", 409);

            DateTime now = _dateTime.Now;

            promotion.IsActive = false;
            promotion.DeactivatedByUserId = _user.UserId;
            promotion.DeactivatedDate = now;
            promotion.LastModified = now;
            promotion.UserModified = _user.UserId;

            await _promoRepo.SaveChangesAsync();

            _promoCache.ClearCache();

            return Result<bool>.Success(true, 200, "تم تعطيل العرض الترويجي وإيقافه بنجاح.");
        }
    }
}
