using Application.Interfaces;
using FluentValidation;

namespace Application.Features.TaxClass.Commands.CreateTaxClass
{
   public class CreateTaxClassValidator : AbstractValidator<CreateTaxClassCommand>
    {

        public CreateTaxClassValidator( IGenericRepository<Domain.Entities.TaxClass> repo )
        {

            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.ClassName)
                .NotEmpty().WithMessage("اسم فئة الضريبه مطلوب")
                .Must(n => n.Trim().Length >= 3).WithMessage("اسم فئة الضريبه يجب ان يتكون من 3 احرف على الاقل")
                .MaximumLength(50).WithMessage("اسم فئة الضريبه يجب الا يتعداى ال50 حرفا")
                .Must(n => !n.Contains("  ")).WithMessage("اسم فئة الضريبه يجب الا يحتوي على مسافتين مزدوجتين")
                .MustAsync(async (name, cte) => !await repo.AnyAsync(u => u.ClassName == name.Trim()))
                .WithMessage( name => $"فئة الضريبة '{name.ClassName}' موجودة مسبقاً.");
            // 🌟 פحص CalculationType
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

    /* اسم الفئة (مثال: Standard 15%, Exempt 0%, Zero-Rated)
ClassName NVARCHAR(50) NOT NULL UNIQUE, 

-- القيود:
1- يمنع المافتين المزدوجه وايضا المسافه في بدالة الاسم وايضا عدد حروف الاسم لا تقل عن 3 احرف
CONSTRAINT [CK_TaxClassName_Clean] CHECK  ((len(ltrim(rtrim([ClassName])))>=(3) AND NOT [ClassName] like ' %' AND NOT [ClassName] like '%  %'))
2- يجب ان يكون CalculationType اما (Percentage, Fixed, Exempt)
 CONSTRAINT [CK_TaxClasses_CalcType] CHECK  (([CalculationType]='EXEMPT' OR [CalculationType]='FIXED' OR [CalculationType]='PERCENTAGE'))

CONSTRAINT CK_TaxClasses_Deactivation CHECK (
    IsActive = 1 OR (IsActive = 0 AND DeactivatedByUserID IS NOT NULL AND DeactivatedDate IS NOT NULL)
) */
}
