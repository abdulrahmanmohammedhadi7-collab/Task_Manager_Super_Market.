using Application.Features.TaxClassws.Commands.CreateTaxClass;
using Application.Interfaces.Persistence;
using Domain.Constants;
using FluentValidation;

namespace Application.Features.TaxClasses.Commands.CreateTaxClass
{
   public class CreateTaxClassValidator : AbstractValidator<CreateTaxClassCommand>
    {

        public CreateTaxClassValidator( IGenericRepository<Domain.Entities.TaxClass> repo )
        {

            CascadeMode = CascadeMode.StopOnFirstFailure;
            RuleFor(x => x.ClassName)
                       .NotEmpty().WithMessage("اسم الفئة الضريبية مطلوب.")
                       .Must(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length >= 3 && n.Trim().Length <= 50 && !n.Contains("  "))
                       .WithMessage("اسم الفئة الضريبية يجب أن يكون بين 3 و 50 حرفاً بدون مسافات مزدوجة.")
                       .MustAsync(async (name, ct) => !await repo.AnyAsync(t => t.ClassName == name.Trim()))
                       .WithMessage("اسم الفئة الضريبية مسجل مسبقاً.");

            RuleFor(x => x.CalculationType)
                .NotEmpty().WithMessage("نوع حساب الضريبة مطلوب.")
                .Must(t => !string.IsNullOrWhiteSpace(t) &&
                           (t.Trim().ToUpperInvariant() == TaxCalculationTypes.Percentage ||
                            t.Trim().ToUpperInvariant() == TaxCalculationTypes.Fixed ||
                            t.Trim().ToUpperInvariant() == TaxCalculationTypes.Exempt))
                .WithMessage($"نوع حساب الضريبة غير صالح. القيم المسموحة: {TaxCalculationTypes.Percentage}, {TaxCalculationTypes.Fixed}, {TaxCalculationTypes.Exempt}.");

            RuleFor(x => x.DefaultRate)
                .GreaterThanOrEqualTo(0m).WithMessage("قيمة/نسبة الضريبة لا يمكن أن تكون سالبة.");

            RuleFor(x => x)
                .Must(x => x.DefaultRate == 0m)
                .WithMessage("الفئة المعفاة من الضريبة (EXEMPT) يجب أن تكون نسبتها 0.")
                .When(x => !string.IsNullOrWhiteSpace(x.CalculationType) &&
                           x.CalculationType.Trim().ToUpperInvariant() == TaxCalculationTypes.Exempt);

            RuleFor(x => x)
                .Must(x => x.DefaultRate <= 100m)
                .WithMessage("نسبة الضريبة المئوية (PERCENTAGE) لا يمكن أن تتجاوز 100%.")
                .When(x => !string.IsNullOrWhiteSpace(x.CalculationType) &&
                           x.CalculationType.Trim().ToUpperInvariant() == TaxCalculationTypes.Percentage);

            RuleFor(x => x.Description)
                .MaximumLength(500).WithMessage("الوصف يجب ألا يتجاوز 500 حرف.")
                .When(x => !string.IsNullOrEmpty(x.Description));
        }



    }

  
}
