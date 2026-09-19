
using FluentValidation;

namespace Application.Features.OpeningBalances.Commands.UpdateOpeningBalance
{
    public class UpdateOpeningBalanceValidator : AbstractValidator<UpdateOpeningBalanceCommand>
    {
        public UpdateOpeningBalanceValidator()
        {
            RuleFor(x => x.BalanceId)
              .GreaterThan(0).WithMessage("يجب اختيار رصيد افتتاحي صالح.");

            RuleFor(x => x.NewAmount).GreaterThanOrEqualTo(0).WithMessage("الرصيد يجب أن يكون موجباً.");
        }
    }
}

