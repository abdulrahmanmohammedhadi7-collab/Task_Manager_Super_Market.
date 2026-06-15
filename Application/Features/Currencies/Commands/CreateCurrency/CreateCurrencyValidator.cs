using Application.Interfaces;
using FluentValidation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Currencies.Commands.CreateCurrency
{
    public class CreateCurrencyValidator : AbstractValidator<CreateCurrencyCommand>
    {
        private readonly ICurrencyRepository _repository;

        public CreateCurrencyValidator(ICurrencyRepository repository)
        {
            _repository = repository;

            RuleFor(x => x.CurrencyCode)
                .NotEmpty().WithMessage("كود العملة مطلوب.")
                .Length(3).WithMessage("يجب أن يتكون كود العملة من 3 أحرف فقط.")
                .Must(code => !code.Contains(" ") && code == code.ToUpper())
                .WithMessage("يجب أن يكون الكود بأحرف كبيرة (Uppercase) وبدون مسافات.");

            RuleFor(x => x.CurrencyName)
                .NotEmpty().WithMessage("اسم العملة مطلوب.")
                .MinimumLength(3).WithMessage("يجب أن يتكون اسم العملة من 3 أحرف على الأقل.");

            RuleFor(x => x.Symbol)
                .NotEmpty().WithMessage("رمز العملة مطلوب.");

            RuleFor(x => x.CurrencyCode)
                .MustAsync(async (code, ct) => await _repository.IsCodeUniqueAsync(code))
                .WithMessage(x => $"كود العملة '{x.CurrencyCode}' مسجل مسبقاً.");

            RuleFor(x => x.CurrencyName)
                .MustAsync(async (name, ct) => await _repository.IsNameUniqueAsync(name.Trim()))
                .WithMessage(x => $"اسم العملة '{x.CurrencyName}' مسجل مسبقاً.");
        }
    }
}