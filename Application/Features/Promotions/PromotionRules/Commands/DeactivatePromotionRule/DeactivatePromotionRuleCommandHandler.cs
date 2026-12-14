using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;


namespace Application.Features.Promotions.PromotionRules.Commands.DeactivatePromotionRule
{
    public class DeactivatePromotionRuleCommandHandler : IRequestHandler<DeactivatePromotionRuleCommand, Result<bool>>
    {
        private readonly IGenericRepository<PromotionRule> _ruleRepo;
        private readonly IPromotionCacheService _promoCache;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;

        public DeactivatePromotionRuleCommandHandler(
            IGenericRepository<PromotionRule> ruleRepo,
            IPromotionCacheService promoCache,
            IDateTimeProvider dateTime,
            ICurrentUserService user)
        {
            _ruleRepo = ruleRepo;
            _promoCache = promoCache;
            _dateTime = dateTime;
            _user = user;
        }

        public async Task<Result<bool>> Handle(DeactivatePromotionRuleCommand request, CancellationToken cancellationToken)
        {
            int userId = _user.UserId;
            if (userId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var rule = await _ruleRepo.GetTrackedAsync(r => r.RuleId == request.RuleId);

            if (rule == null)
                return Result<bool>.Failure("قاعدة العرض المطلوبة غير موجودة.", 404);

            if (!rule.IsActive)
                return Result<bool>.Failure("قاعدة العرض معطّلة مسبقاً.", 409);

            // 🌟 حماية منطقية: منع تعطيل آخر قاعدة فعالة في عرض فعال (لكي لا يتحول لعرض فارغ!)
            bool hasAnotherActiveRule = await _ruleRepo.AnyAsync(
                r => r.PromoId == rule.PromoId && r.RuleId != rule.RuleId && r.IsActive);

            if (!hasAnotherActiveRule)
            {
                return Result<bool>.Failure(
                    "لا يمكن تعطيل القاعدة الفعالة الوحيدة في العرض؛ أضف قاعدة بديلة أولاً أو قم بتعطيل العرض بالكامل.", 409);
            }

            DateTime now = _dateTime.Now;

            rule.IsActive = false;
            rule.DeactivatedByUserId = _user.UserId;
            rule.DeactivatedDate = now;
            rule.LastModified = now;
            rule.UserModified = _user.UserId;

            await _ruleRepo.SaveChangesAsync();
            _promoCache.ClearCache();

            return Result<bool>.Success(true, 200, "تم تعطيل قاعدة العرض بنجاح.");
        }
    }
}
