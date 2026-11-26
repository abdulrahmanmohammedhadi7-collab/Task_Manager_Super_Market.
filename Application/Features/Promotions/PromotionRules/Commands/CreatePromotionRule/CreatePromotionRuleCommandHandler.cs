using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;

namespace Application.Features.Promotions.PromotionRules.Commands.CreatePromotionRule
{
    public class CreatePromotionRuleCommandHandler : IRequestHandler<CreatePromotionRuleCommand, Result<int>>
    {
        private readonly IGenericRepository<PromotionRule> _ruleRepo;
        private readonly IPromotionRepository _promoRepo;
        private readonly IPromotionCacheService _promoCache;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;

        public CreatePromotionRuleCommandHandler(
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

        public async Task<Result<int>> Handle(CreatePromotionRuleCommand request, CancellationToken cancellationToken)
        {

            // 1. فحص صحة العرض الأب وجلب نوع العرض لفحص توافق القاعدة معه
            var promo = await _promoRepo.GetAsync(
                predicate: p => p.PromoId == request.PromoId,
                selector: p => new { p.IsActive, PromoTypeName = p.PromoType.TypeName });

            if (promo == null)
                return Result<int>.Failure("العرض الترويجي غير موجود.", 404);

            if (!promo.IsActive)
                return Result<int>.Failure("لا يمكن إضافة قاعدة لعرض معطّل.", 400);

            // 2. فحص توافق القيم مع نوع العرض
            if (promo.PromoTypeName == PromoTypes.PercentDiscount && request.RewardValue > 100m)
                return Result<int>.Failure("في عروض النسبة المئوية، لا يمكن أن تتجاوز نسبة الخصم 100%.", 400);

            if (promo.PromoTypeName == PromoTypes.BOGO)
            {
                if (request.ThresholdValue <= 0m)
                    return Result<int>.Failure("في عروض BOGO، يجب أن يكون الحد الأدنى للكمية أكبر من الصفر.", 400);

                if (request.ThresholdValue % 1m != 0m || request.RewardValue % 1m != 0m)
                    return Result<int>.Failure("في عروض BOGO، يجب أن تكون الكميات أرقاماً صحيحة بدون كسور.", 400);
            }

            DateTime now = _dateTime.Now;

            var rule = new PromotionRule
            {
                PromoId = request.PromoId,
                ThresholdValue = request.ThresholdValue,
                RewardValue = request.RewardValue,
                IsActive = true,
                CreatedAt = now,
                CreatedBy = _user.UserId,
                LastModified = now,
                UserModified = _user.UserId
            };

             await _ruleRepo.AddAsync(rule);

            _promoCache.ClearCache();

            return Result<int>.Success(rule.RuleId, 201, "تم إضافة قاعدة العرض بنجاح.");
        }
    }
}
