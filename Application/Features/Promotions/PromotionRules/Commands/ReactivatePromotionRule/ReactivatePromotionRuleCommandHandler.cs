

using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;

namespace Application.Features.Promotions.PromotionRules.Commands.ReactivatePromotionRule
{
    public class ReactivatePromotionRuleCommandHandler : IRequestHandler<ReactivatePromotionRuleCommand, Result<bool>>
    {
        private readonly IGenericRepository<PromotionRule> _ruleRepo;
        private readonly IGenericRepository<Promotion> _promoRepo;
        private readonly IPromotionCacheService _promoCache;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;

        public ReactivatePromotionRuleCommandHandler(
            IGenericRepository<PromotionRule> ruleRepo,
            IGenericRepository<Promotion> promoRepo,
            IPromotionCacheService promoCache,
            IDateTimeProvider dateTime,
            ICurrentUserService user)
        {
            _ruleRepo = ruleRepo;
            _promoRepo = promoRepo;
            _promoCache = promoCache;
            _dateTime = dateTime;
            _user = user;
        }

        public async Task<Result<bool>> Handle(ReactivatePromotionRuleCommand request, CancellationToken cancellationToken)
        {
            int userId = _user.UserId;
            if (userId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var rule = await _ruleRepo.GetTrackedAsync(r => r.RuleId == request.RuleId);

            if (rule == null)
                return Result<bool>.Failure("قاعدة العرض المطلوبة غير موجودة.", 404);

            if (rule.IsActive)
                return Result<bool>.Failure("قاعدة العرض مفعّلة بالفعل.", 409);

            // فحص فعالية العرض الأب
            bool isPromoActive = await _promoRepo.AnyAsync(p => p.PromoId == rule.PromoId && p.IsActive);
            if (!isPromoActive)
                return Result<bool>.Failure("لا يمكن تفعيل قاعدة تابعة لعرض معطّل.", 400);

            // حماية قيد UQ_PromotionRules_Threshold قبل التفعيل
            bool conflictThreshold = await _ruleRepo.AnyAsync(
                r => r.PromoId == rule.PromoId
                  && r.RuleId != rule.RuleId
                  && r.ThresholdValue == rule.ThresholdValue
                  && r.IsActive);

            if (conflictThreshold)
                return Result<bool>.Failure("لا يمكن تفعيل هذه القاعدة لوجود قاعدة أخرى فعالة بنفس الحد الأدنى للكمية في نفس العرض.", 409);

            DateTime now = _dateTime.Now;

            rule.IsActive = true;
            rule.DeactivatedByUserId = null;
            rule.DeactivatedDate = null;
            rule.LastModified = now;
            rule.UserModified = _user.UserId;
            await _ruleRepo.SaveChangesAsync();

            _promoCache.ClearCache();

            return Result<bool>.Success(true, 200, "تم إعادة تفعيل قاعدة العرض بنجاح.");
        }
    }
}
