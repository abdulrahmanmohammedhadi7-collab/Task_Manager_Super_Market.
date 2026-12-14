using FluentValidation;

namespace Application.Features.Periods.Commands.ClosePeriod
{
    public class ClosePeriodValidator : AbstractValidator<ClosePeriodCommand>
    {
        public ClosePeriodValidator()
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.PeriodId)
                .GreaterThan(0)
                .WithMessage("رقم الوردية غير صالح.");

            RuleFor(x => x.ActualCashYER)
                .GreaterThanOrEqualTo(0m)
                .WithMessage("المبلغ الفعلي المعدود في الدرج لا يمكن أن يكون سالباً.");

            RuleFor(x => x.ClosingNotes)
                .MaximumLength(1000)
                .WithMessage("ملاحظات الإغلاق يجب ألا تتجاوز 1000 حرف.")
                .When(x => !string.IsNullOrEmpty(x.ClosingNotes));
        }
    }
}