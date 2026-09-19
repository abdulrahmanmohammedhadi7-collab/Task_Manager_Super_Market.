

using Application.Interfaces;
using FluentValidation;

namespace Application.Features.TaxClass.Commands.UpdateTaxClass
{
    public class UpdateTaxClassValidator : AbstractValidator<UpdateTaxClassCommand>
    {
        public UpdateTaxClassValidator(IGenericRepository<Domain.Entities.TaxClass> repo)
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.ClassName)
                .NotEmpty().WithMessage("اسم فئة الضريبه")
                .Must(n => n.Trim().Length >= 3).WithMessage("اسم فئة الضريبه يجب ان يتكون من 3 احرف على الاقل")
                .MaximumLength(50).WithMessage("اسم فئة الضريبه يجب الا يتعداى ال50 حرفا")
                .Must(n => !n.Contains("  ")).WithMessage("اسم فئة الضريبه يجب الا يحتوي على مسافتين مزدوجتين");

            RuleFor(x => x)
           .MustAsync(async (cmd, ct) => !await repo.AnyAsync(u => u.ClassName == cmd.ClassName.Trim() && u.TaxClassId != cmd.TaxClassId))
           .WithMessage(cmd => $"اسم ফئة الضريبة '{cmd.ClassName}' مسجل لفئة أخرى.");

            RuleFor(x => x.CalculationType)
             .Must(ct => new[] { "PERCENTAGE", "FIXED", "EXEMPT" }.Contains(ct.ToUpper()))
             .WithMessage("نوع العملية الحسابية يجب أن يكون: PERCENTAGE, FIXED, أو EXEMPT.");

            // 🌟 פحص DefaultRate
            RuleFor(x => x.DefaultRate)
            // أ) حالة الـ PERCENTAGE (من 0 إلى 100)
            .InclusiveBetween(0, 100).WithMessage("نسبة الضريبة يجب أن تكون بين 0 و 100%.")
             .When(x => x.CalculationType.ToUpper() == "PERCENTAGE")

            // ب) حالة الـ FIXED (أي رقم موجب)
             .GreaterThanOrEqualTo(0).WithMessage("مبلغ الضريبة الثابت لا يمكن أن يكون سالباً.")
             .When(x => x.CalculationType.ToUpper() == "FIXED")

                 // ج) حالة الـ EXEMPT (إجباري أن تكون صفر!)
                .Equal(0).WithMessage("الفئة المعفاة (EXEMPT) يجب أن يكون مقدار الضريبة لها 0.")
                .When(x => x.CalculationType.ToUpper() == "EXEMPT");
        }




    }
}
