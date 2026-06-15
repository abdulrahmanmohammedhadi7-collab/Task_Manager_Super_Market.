using FluentValidation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.ExchangeRates.Commands.AddExchangeRate
{
    public class AddExchangeRateValidator : AbstractValidator<AddExchangeRateCommand>
    {
        public AddExchangeRateValidator()
        {
            RuleFor(x => x.CurrencyId)
                .GreaterThan(0).WithMessage("يجب تحديد عملة صحيحة.");

            RuleFor(x => x.RateToLocal)
                .GreaterThan(0).WithMessage("سعر الصرف يجب أن يكون رقماً موجباً أكبر من الصفر.");
        }
    }
}
