

using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;

namespace Application.Features.Promotions.PromotionRules.Commands.UpdatePromotionRule
{
    public class UpdatePromotionRuleValidator : AbstractValidator<UpdatePromotionRuleCommand>
    {
        private readonly IGenericRepository<PromotionRule> _ruleRepo;

        public UpdatePromotionRuleValidator(IGenericRepository<PromotionRule> ruleRepo)
        {
            _ruleRepo = ruleRepo;

            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.RuleId)
                .GreaterThan(0)
                .WithMessage("رقم القاعدة غير صالح.");

            RuleFor(x => x.ThresholdValue)
                .GreaterThanOrEqualTo(0m)
                .WithMessage("الحد الأدنى للكمية (ThresholdValue) لا يمكن أن يكون سالباً.");

            RuleFor(x => x.RewardValue)
                .GreaterThan(0m)
                .WithMessage("قيمة المكافأة/الخصم (RewardValue) يجب أن تكون أكبر من الصفر.");

            RuleFor(x => x.RuleId)
                .MustAsync(async (ruleId, ct) => await _ruleRepo.AnyAsync(r => r.RuleId == ruleId))
                .WithMessage("قاعدة العرض المطلوبة غير موجودة.")
                .When(x => x.RuleId > 0);
        }
    }
}
