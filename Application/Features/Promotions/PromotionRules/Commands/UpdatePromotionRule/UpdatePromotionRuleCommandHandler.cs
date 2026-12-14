using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;

namespace Application.Features.Promotions.PromotionRules.Commands.UpdatePromotionRule
{
    public class UpdatePromotionRuleCommandHandler : IRequestHandler<UpdatePromotionRuleCommand, Result<bool>>
    {
        private readonly IGenericRepository<PromotionRule> _ruleRepo;
        private readonly IPromotionRepository _promoRepo;
        private readonly IPromotionCacheService _promoCache;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;

        public UpdatePromotionRuleCommandHandler(
            IGenericRepository<PromotionRule> ruleRepo,
            IPromotionRepository promoRepo,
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

        public async Task<Result<bool>> Handle(UpdatePromotionRuleCommand request, CancellationToken cancellationToken)
        {
            int userId = _user.UserId;
            if (userId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var rule = await _ruleRepo.GetTrackedAsync(r => r.RuleId == request.RuleId);

            if (rule == null)
                return Result<bool>.Failure("قاعدة العرض المطلوبة غير موجودة.", 404);

            if (!rule.IsActive)
                return Result<bool>.Failure("لا يمكن تعديل قاعدة معطّلة. يرجى تفعيلها أولاً.", 400);

            // فحص فعالية العرض الأب وجلب نوعه
            var promo = await _promoRepo.GetAsync(
                predicate: p => p.PromoId == rule.PromoId,
                selector: p => new { p.IsActive, PromoTypeName = p.PromoType.TypeName });

            if (promo == null || !promo.IsActive)
                return Result<bool>.Failure("لا يمكن تعديل قاعدة تابعة لعرض معطّل.", 400);

            // فحص عدم تكرار ThresholdValue مع قاعدة أخرى فعالة لنفس العرض
            bool duplicateThreshold = await _ruleRepo.AnyAsync(
                r => r.RuleId != rule.RuleId
                  && r.PromoId == rule.PromoId
                  && r.ThresholdValue == request.ThresholdValue
                  && r.IsActive);

            if (duplicateThreshold)
                return Result<bool>.Failure("توجد قاعدة أخرى فعالة في نفس العرض بنفس الحد الأدنى للكمية.", 409);

            // فحص توافق القيم مع نوع العرض
            if (promo.PromoTypeName == PromoTypes.PercentDiscount && request.RewardValue > 100m)
                return Result<bool>.Failure("في عروض النسبة المئوية، لا يمكن أن تتجاوز نسبة الخصم 100%.", 400);

            if (promo.PromoTypeName == PromoTypes.BOGO)
            {
                if (request.ThresholdValue <= 0m)
                    return Result<bool>.Failure("في عروض BOGO، يجب أن يكون الحد الأدنى للكمية أكبر من الصفر.", 400);

                if (request.ThresholdValue % 1m != 0m || request.RewardValue % 1m != 0m)
                    return Result<bool>.Failure("في عروض BOGO، يجب أن تكون الكميات أرقاماً صحيحة بدون كسور.", 400);
            }

            rule.ThresholdValue = request.ThresholdValue;
            rule.RewardValue = request.RewardValue;
            rule.LastModified = _dateTime.Now;
            rule.UserModified = _user.UserId;

             await _ruleRepo.SaveChangesAsync();

            _promoCache.ClearCache();

            return Result<bool>.Success(true, 200, "تم تعديل قاعدة العرض بنجاح.");
        }
    }
}
