using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;


namespace Application.Features.Currencies.Commands.UpdateCurrency
{


    public class UpdateCurrencyValidator : AbstractValidator<UpdateCurrencyCommand>
    {
        public UpdateCurrencyValidator(IGenericRepository<Currency> currencyRepo)
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.CurrencyId).GreaterThan(0).WithMessage("رقم العملة غير صالح.");

            RuleFor(x => x.CurrencyCode)
                .NotEmpty().WithMessage("رمز العملة مطلوب.")
                .Must(c => c.Trim().Length == 3 && c.Trim().All(ch => ch is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z')))
                .WithMessage("رمز العملة يجب أن يتكون من 3 أحرف إنجليزية بالضبط.")
                .MustAsync(async (cmd, code, ct) => !await currencyRepo.AnyAsync(
                    c => c.CurrencyCode == code.Trim().ToUpperInvariant() && c.CurrencyId != cmd.CurrencyId))
                .WithMessage(x => $"رمز العملة '{x.CurrencyCode.Trim().ToUpperInvariant()}' مستخدم لعملة أخرى.");

            RuleFor(x => x.CurrencyName)
                .NotEmpty().WithMessage("اسم العملة مطلوب.")
                .Must(n => n.Trim().Length >= 3 && n.Trim().Length <= 50)
                .WithMessage("اسم العملة يجب أن يكون بين 3 و 50 حرفاً.")
                .Must(n => !n.Contains("  "))
                .WithMessage("اسم العملة لا يجب أن يحتوي على مسافات مزدوجة.")
                .MustAsync(async (cmd, name, ct) => !await currencyRepo.AnyAsync(
                    c => c.CurrencyName == name.Trim() && c.CurrencyId != cmd.CurrencyId))
                .WithMessage(x => $"اسم العملة '{x.CurrencyName.Trim()}' مستخدم لعملة أخرى.");

            RuleFor(x => x.Symbol)
                .Must(s => s!.Trim().Length <= 5)
                .WithMessage("رمز الاختصار يجب ألا يتجاوز 5 أحرف.")
                .When(x => !string.IsNullOrWhiteSpace(x.Symbol));
        }
    }
}
