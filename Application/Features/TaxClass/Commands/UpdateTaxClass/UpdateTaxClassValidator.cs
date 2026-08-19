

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


        }




    }
}
