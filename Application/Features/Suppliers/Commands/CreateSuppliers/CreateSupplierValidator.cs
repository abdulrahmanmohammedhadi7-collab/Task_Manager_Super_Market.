using Application.Interfaces;
using FluentValidation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Suppliers.Commands.CreateSuppliers
{
    public class CreateSupplierValidator : AbstractValidator<CreateSupplierCommand>
    {
        public CreateSupplierValidator(ISupplierRepository repo)
        {
            RuleFor(x => x.Name)
                .NotEmpty()
                .WithMessage("اسم المورد مطلوب.")
                .MinimumLength(3)
                .WithMessage("اسم المورد يجب أن يحتوي على 3 أحرف على الأقل.")
                .Must(name => !name.StartsWith(" ") && !name.Contains("  "))
                .WithMessage("اسم المورد يحتوي على مسافات غير صالحة.");

            RuleFor(x => x.Name)
                .MustAsync(async (name, ct) => await repo.IsNameUniqueAsync(name))
                .WithMessage("اسم المورد مسجل مسبقاً.");

            RuleFor(x => x.Phone)
                .Length(9)
                .WithMessage("رقم الهاتف يجب أن يتكون من 9 أرقام.")
                .Matches(@"^\d+$")
                .WithMessage("رقم الهاتف يجب أن يحتوي على أرقام فقط دون حروف أو رموز أو مسافات.")
                .When(x => !string.IsNullOrWhiteSpace(x.Phone));

            RuleFor(x => x.Phone)
                .MustAsync(async (phone, ct) => await repo.IsPhoneUniqueAsync(phone!))
                .WithMessage("رقم الهاتف مسجل لمورد آخر.")
                .When(x => !string.IsNullOrWhiteSpace(x.Phone));
        }
    } 
}
