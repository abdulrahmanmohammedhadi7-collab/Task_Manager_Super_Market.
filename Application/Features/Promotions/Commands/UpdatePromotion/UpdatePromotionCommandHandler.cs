using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;

namespace Application.Features.Promotions.Commands.UpdatePromotion
{
    public class UpdatePromotionCommandHandler : IRequestHandler<UpdatePromotionCommand, Result<bool>>
    {
        private readonly IGenericRepository<Promotion> _promoRepo;
        private readonly IPromotionCacheService _promoCache;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;

        public UpdatePromotionCommandHandler(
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

        public async Task<Result<bool>> Handle(UpdatePromotionCommand request, CancellationToken cancellationToken)
        {
            int userId = _user.UserId;
            if (userId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var promotion = await _promoRepo.GetTrackedAsync(p => p.PromoId == request.PromoId);

            if (promotion == null)
                return Result<bool>.Failure("العرض الترويجي المطلوب غير موجود.", 404);

            if (!promotion.IsActive)
                return Result<bool>.Failure("لا يمكن تعديل عرض معطّل. يرجى تفعيله أولاً.", 400);

            promotion.PromoName = request.PromoName.Trim();
            promotion.StartDate = request.StartDate;
            promotion.EndDate = request.EndDate;
            promotion.Priority = request.Priority;
            promotion.LastModified = _dateTime.Now;
            promotion.UserModified = userId;

            await _promoRepo.SaveChangesAsync();

            _promoCache.ClearCache();

            return Result<bool>.Success(true, 200, "تم تعديل بيانات العرض الترويجي بنجاح.");
        }
    }
}