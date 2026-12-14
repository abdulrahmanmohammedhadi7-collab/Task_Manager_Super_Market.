

using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;

namespace Application.Features.Promotions.Commands.UpdatePromotion
{
    public class UpdatePromotionValidator : AbstractValidator<UpdatePromotionCommand>
    {
        private readonly IGenericRepository<Promotion> _promoRepo;

        public UpdatePromotionValidator(IGenericRepository<Promotion> promoRepo)
        {
            _promoRepo = promoRepo;

            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.PromoId)
                .GreaterThan(0)
                .WithMessage("رقم العرض غير صالح.");

            RuleFor(x => x.PromoName)
                .NotEmpty().WithMessage("اسم العرض مطلوب.")
                .Must(name => !string.IsNullOrWhiteSpace(name) && name.Trim().Length >= 3)
                .WithMessage("اسم العرض يجب أن يحتوي على 3 أحرف حقيقية على الأقل.")
                .Must(name => !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= 150)
                .WithMessage("اسم العرض يجب ألا يتجاوز 150 حرفاً.")
                .Must(name => name != null && !name.Contains("  "))
                .WithMessage("اسم العرض لا يجب أن يحتوي على مسافات مزدوجة متتالية.");

            RuleFor(x => x)
                .MustAsync(async (cmd, ct) => !await _promoRepo.AnyAsync(
                    p => p.PromoId != cmd.PromoId && p.PromoName == cmd.PromoName.Trim()))
                .WithMessage("اسم العرض مسجل لعرض آخر مسبقاً.")
                .When(x => x.PromoId > 0 && !string.IsNullOrWhiteSpace(x.PromoName));

            RuleFor(x => x.Priority)
                .GreaterThanOrEqualTo(0)
                .WithMessage("الأولوية لا يمكن أن تكون سالبة.");

            RuleFor(x => x.EndDate)
                .GreaterThanOrEqualTo(x => x.StartDate)
                .WithMessage("تاريخ نهاية العرض يجب أن يكون بعد تاريخ البداية.");
        }
    }
}
