

using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;

namespace Application.Features.Promotions.PromotionRules.Commands.CreatePromotionRule
{
    public class CreatePromotionRuleValidator : AbstractValidator<CreatePromotionRuleCommand>
    {
        private readonly IGenericRepository<PromotionRule> _ruleRepo;

        public CreatePromotionRuleValidator(IGenericRepository<PromotionRule> ruleRepo)
        {
            _ruleRepo = ruleRepo;

            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.PromoId)
                .GreaterThan(0)
                .WithMessage("رقم العرض الترويجي غير صالح.");

            RuleFor(x => x.ThresholdValue)
                .GreaterThanOrEqualTo(0m)
                .WithMessage("الحد الأدنى للكمية (ThresholdValue) لا يمكن أن يكون سالباً.");

            RuleFor(x => x.RewardValue)
                .GreaterThan(0m)
                .WithMessage("قيمة المكافأة/الخصم (RewardValue) يجب أن تكون أكبر من الصفر.");

            // حماية قيد UQ_PromotionRules_Threshold (عدم تكرار نفس العتبة في قواعد فعالة لنفس العرض)
            RuleFor(x => x)
                .MustAsync(async (cmd, ct) => !await _ruleRepo.AnyAsync(
                    r => r.PromoId == cmd.PromoId && r.ThresholdValue == cmd.ThresholdValue && r.IsActive))
                .WithMessage("توجد قاعدة فعالة مسجلة مسبقاً بنفس الحد الأدنى للكمية في هذا العرض.")
                .When(x => x.PromoId > 0 && x.ThresholdValue >= 0m);
        }
    }
}
