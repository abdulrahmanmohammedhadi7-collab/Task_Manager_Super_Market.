using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;


namespace Application.Features.Currencies.Commands.CreateCurrency
{


    public class CreateCurrencyValidator : AbstractValidator<CreateCurrencyCommand>
    {
        public CreateCurrencyValidator(IGenericRepository<Currency> currencyRepo)
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.CurrencyCode)
                .NotEmpty().WithMessage("رمز العملة مطلوب.")
                .Must(c => c.Trim().Length == 3 && c.Trim().All(ch => ch is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z')))
                .WithMessage("رمز العملة يجب أن يتكون من 3 أحرف إنجليزية بالضبط (مثل EUR أو GBP).")
                .MustAsync(async (code, ct) => !await currencyRepo.AnyAsync(c => c.CurrencyCode == code.Trim().ToUpperInvariant()))
                .WithMessage(x => $"رمز العملة '{x.CurrencyCode.Trim().ToUpperInvariant()}' مسجل مسبقاً.");

            RuleFor(x => x.CurrencyName)
                .NotEmpty().WithMessage("اسم العملة مطلوب.")
                .Must(n => n.Trim().Length >= 3 && n.Trim().Length <= 50)
                .WithMessage("اسم العملة يجب أن يكون بين 3 و 50 حرفاً.")
                .Must(n => !n.Contains("  "))
                .WithMessage("اسم العملة لا يجب أن يحتوي على مسافات مزدوجة.")
                .MustAsync(async (name, ct) => !await currencyRepo.AnyAsync(c => c.CurrencyName == name.Trim()))
                .WithMessage(x => $"اسم العملة '{x.CurrencyName.Trim()}' مسجل مسبقاً.");

            RuleFor(x => x.Symbol)
                .Must(s => s!.Trim().Length <= 5)
                .WithMessage("رمز الاختصار يجب ألا يتجاوز 5 أحرف.")
                .When(x => !string.IsNullOrWhiteSpace(x.Symbol));

            RuleFor(x => x.InitialExchangeRate)
                .GreaterThan(0m).WithMessage("سعر الصرف الافتتاحي يجب أن يكون أكبر من الصفر.")
                .When(x => x.InitialExchangeRate.HasValue);
        }
    }
}
