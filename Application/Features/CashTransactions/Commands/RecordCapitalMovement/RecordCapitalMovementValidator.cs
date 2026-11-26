using Domain.Constants;
using FluentValidation;

namespace Application.Features.CashTransactions.Commands.RecordCapitalMovement
{
    public class RecordCapitalMovementValidator : AbstractValidator<RecordCapitalMovementCommand>
    {
        public RecordCapitalMovementValidator()
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;


            RuleFor(x => x.AccountId).GreaterThan(0).WithMessage("الحساب المالي غير صالح.");
            RuleFor(x => x.MethodId).GreaterThan(0).WithMessage("طريقة الدفع غير صالحة.");
            RuleFor(x => x.CurrencyId).GreaterThan(0).WithMessage("العملة غير صالحة.");
            RuleFor(x => x.OriginalAmount).GreaterThan(0m).WithMessage("المبلغ يجب أن يكون أكبر من الصفر.");
            RuleFor(x => x.Notes)
                .NotEmpty().WithMessage("يجب توضيح بيان حركة رأس المال.")
                .MinimumLength(3).MaximumLength(500);
            RuleFor(x => x.ExchangeRate).GreaterThan(0m).When(x => x.ExchangeRate.HasValue);
            RuleFor(x => x)
                .Must(x => !x.ExchangeRate.HasValue || x.ExchangeRate.Value == 1m)
                .WithMessage("سعر الصرف لليمني يجب أن يكون 1.")
                .When(x => x.CurrencyId == CurrencyConsts.YER);
        }
    }
}
