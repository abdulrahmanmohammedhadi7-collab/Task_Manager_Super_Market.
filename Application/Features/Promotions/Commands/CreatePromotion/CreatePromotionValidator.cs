

using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;

namespace Application.Features.Promotions.Commands.CreatePromotion
{
    public class CreatePromotionValidator : AbstractValidator<CreatePromotionCommand>
    {
        private readonly IGenericRepository<Promotion> _promoRepo;

        public CreatePromotionValidator(IGenericRepository<Promotion> promoRepo)
        {
            _promoRepo = promoRepo;

            CascadeMode = CascadeMode.StopOnFirstFailure;

            // 1. فحص بيانات رأس العرض
            RuleFor(x => x.PromoName)
                .NotEmpty().WithMessage("اسم العرض مطلوب.")
                .Must(name => !string.IsNullOrWhiteSpace(name) && name.Trim().Length >= 3)
                .WithMessage("اسم العرض يجب أن يحتوي على 3 أحرف حقيقية على الأقل.")
                .Must(name => !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= 150)
                .WithMessage("اسم العرض يجب ألا يتجاوز 150 حرفاً.")
                .Must(name => name != null && !name.Contains("  "))
                .WithMessage("اسم العرض لا يجب أن يحتوي على مسافات مزدوجة متتالية.")
                .MustAsync(async (name, ct) => !await _promoRepo.AnyAsync(p => p.PromoName == name.Trim()))
                .WithMessage("اسم العرض مسجل مسبقاً.");

            // 2. فحص الأرقام المرجعية (النوع والهدف)
            RuleFor(x => x.PromoTypeId)
                .GreaterThan(0).WithMessage("يجب تحديد نوع العرض.");

            RuleFor(x => x.TargetId)
                .GreaterThan(0).WithMessage("يجب تحديد هدف العرض.");

            // 3. فحص الأولوية (لا يمكن أن تكون سالبة)
            RuleFor(x => x.Priority)
                .GreaterThanOrEqualTo(0).WithMessage("الأولوية يجب أن تكون 0 أو رقماً موجباً.");

            // 4. فحص التواريخ (تاريخ النهاية يجب ألا يكون قبل تاريخ البداية)
            RuleFor(x => x.EndDate)
                .GreaterThanOrEqualTo(x => x.StartDate)
                .WithMessage("تاريخ نهاية العرض لا يمكن أن يكون قبل تاريخ البداية.");

            // 5. فحص القواعد (يجب وجود قاعدة واحدة على الأقل)
            RuleFor(x => x.Rules)
                .NotEmpty().WithMessage("يجب إدخال قاعدة واحدة على الأقل (شرط ومكافأة) للعرض.");

            // 🌟 6. الحماية المعمارية: منع تكرار نفس "الحد الأدنى للكمية" في نفس العرض! 🌟

            // 2. فحص القواعد الأولية (Rules)
            RuleFor(x => x.Rules)
                .NotEmpty().WithMessage("يجب إضافة قاعدة خصم واحدة على الأقل للعرض.")
                .Must(rules => rules.Select(r => r.ThresholdValue).Distinct().Count() == rules.Count)
                .WithMessage("لا يمكن تكرار نفس الحد الأدنى للكمية (ThresholdValue) في قواعد نفس العرض.");

            RuleForEach(x => x.Rules).ChildRules(rule =>
            {
                rule.RuleFor(r => r.ThresholdValue)
                    .GreaterThanOrEqualTo(0m)
                    .WithMessage("الحد الأدنى للكمية (ThresholdValue) لا يمكن أن يكون سالباً.");

                rule.RuleFor(r => r.RewardValue)
                    .GreaterThan(0m)
                    .WithMessage("قيمة المكافأة/الخصم (RewardValue) يجب أن تكون أكبر من الصفر.");
            });

            // 3. فحص الأصناف/الأقسام المستهدفة (TargetItemIds)
            RuleFor(x => x.TargetItemIds)
                .NotEmpty().WithMessage("يجب اختيار منتج واحد أو قسم واحد على الأقل للعرض.")
                .Must(ids => ids.Distinct().Count() == ids.Count)
                .WithMessage("لا يمكن تكرار نفس المنتج أو القسم أكثر من مرة في نفس العرض.");

            RuleForEach(x => x.TargetItemIds)
                .GreaterThan(0)
                .WithMessage("أحد أرقام المنتجات أو الأقسام المحددة غير صالح.");
        }
    }

  
}
