using FluentValidation;

namespace Application.Features.Periods.Commands.OpenNewPeriod
{
    public class OpenPeriodValidator : AbstractValidator<OpenPeriodCommand>
    {
        public OpenPeriodValidator()
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.RegisterId)
                .GreaterThan(0)
                .WithMessage("يجب اختيار جهاز كاشير صالح.");

            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("اسم الوردية مطلوب.")
                .Must(name => !string.IsNullOrWhiteSpace(name) && name.Trim().Length >= 3)
                .WithMessage("اسم الوردية يجب أن يحتوي على 3 أحرف حقيقية على الأقل.")
                .Must(name => !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= 50)
                .WithMessage("اسم الوردية يجب ألا يتجاوز 50 حرفاً.")
                .Must(name => name != null && !name.Contains("  "))
                .WithMessage("اسم الوردية لا يجب أن يحتوي على مسافات مزدوجة متتالية.");

            RuleFor(x => x.OpeningCashYER)
                .GreaterThanOrEqualTo(0m)
                .WithMessage("الرصيد الافتتاحي للدرج لا يمكن أن يكون سالباً.");
        }
    }
}