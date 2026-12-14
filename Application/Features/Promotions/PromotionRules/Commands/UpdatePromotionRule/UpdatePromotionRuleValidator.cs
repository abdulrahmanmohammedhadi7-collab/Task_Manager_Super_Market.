using FluentValidation;

namespace Application.Features.Promotions.PromotionRules.Commands.UpdatePromotionRule
{
    public class UpdatePromotionRuleValidator : AbstractValidator<UpdatePromotionRuleCommand>
    {
        public UpdatePromotionRuleValidator()
        {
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
        }
    }
}