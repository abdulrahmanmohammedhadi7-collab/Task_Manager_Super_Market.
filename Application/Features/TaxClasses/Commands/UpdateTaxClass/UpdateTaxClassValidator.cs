using Application.Interfaces.Persistence;
using FluentValidation;

namespace Application.Features.TaxClass.Commands.UpdateTaxClass
{

        public class UpdateTaxClassValidator : AbstractValidator<UpdateTaxClassCommand>
        {
            public UpdateTaxClassValidator(IGenericRepository<Domain.Entities.TaxClass> taxRepo)
            {
                CascadeMode = CascadeMode.StopOnFirstFailure;

                RuleFor(x => x.TaxClassId).GreaterThan(0).WithMessage("رقم الفئة الضريبية غير صالح.");

                RuleFor(x => x.ClassName)
                    .NotEmpty().WithMessage("اسم الفئة الضريبية مطلوب.")
                    .Must(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length >= 3)
                    .WithMessage("اسم الفئة يجب أن يحتوي على 3 أحرف حقيقية على الأقل.")
                    .Must(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length <= 50)
                    .WithMessage("اسم الفئة يجب ألا يتجاوز 50 حرفاً.")
                    .Must(n => n != null && !n.Contains("  "))
                    .WithMessage("اسم الفئة لا يجب أن يحتوي على مسافات مزدوجة.");

                RuleFor(x => x)
                    .MustAsync(async (cmd, ct) => !await taxRepo.AnyAsync(
                        t => t.TaxClassId != cmd.TaxClassId && t.ClassName == cmd.ClassName.Trim()))
                    .WithMessage("اسم الفئة الضريبية مسجل لفئة أخرى مسبقاً.")
                    .When(x => x.TaxClassId > 0 && !string.IsNullOrWhiteSpace(x.ClassName));

                RuleFor(x => x.NewRate)
                    .GreaterThanOrEqualTo(0m).WithMessage("قيمة/نسبة الضريبة لا يمكن أن تكون سالبة.");

                RuleFor(x => x.Description)
                    .MaximumLength(500).WithMessage("الوصف يجب ألا يتجاوز 500 حرف.")
                    .When(x => !string.IsNullOrEmpty(x.Description));
            }
        }


    }

