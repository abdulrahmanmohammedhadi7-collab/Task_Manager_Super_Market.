using Application.Features.Currencies.Commands.CreateCurrency;
using Application.Interfaces;
using FluentValidation;


namespace Application.Features.Currencies.Commands.UpdateCurrency
{
    public class UpdateCurrencyValidator : AbstractValidator<UpdateCurrencyCommand>
    {
        private readonly ICurrencyRepository _repository;

        public UpdateCurrencyValidator(ICurrencyRepository repository)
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
          .MustAsync(async (command, code, ct) => await _repository.IsCodeUniqueAsync(code, command.CurrencyId))
          .WithMessage(x => $"كود العملة '{x.CurrencyCode}' مسجل لعملة أخرى.");

            RuleFor(x => x.CurrencyName)
                .MustAsync(async (command, name, ct) => await _repository.IsNameUniqueAsync(name.Trim(), command.CurrencyId))
                .WithMessage(x => $"اسم العملة '{x.CurrencyName}' مسجل لعملة أخرى.");
        }
    }
}
