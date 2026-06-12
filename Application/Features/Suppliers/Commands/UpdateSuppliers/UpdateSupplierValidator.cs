using Application.Interfaces;
using FluentValidation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Suppliers.Commands.UpdateSuppliers
{
    public class UpdateSupplierValidator : AbstractValidator<UpdateSupplierCommand>
    {
        private readonly ISupplierRepository _repository;

        public UpdateSupplierValidator(ISupplierRepository repository)
        {
            _repository = repository;

            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("اسم المورد مطلوب.")
                .MaximumLength(150).WithMessage("اسم المورد يجب ألا يتجاوز 150 حرفاً.")
                .Must(name => name.Trim().Length >= 3).WithMessage("اسم المورد يجب أن يتكون من 3 أحرف حقيقية على الأقل.")
                .Must(name => !name.StartsWith(" ")).WithMessage("اسم المورد لا يمكن أن يبدأ بمسافة فارغة.")
                .Must(name => !name.Contains("  ")).WithMessage("اسم المورد لا يمكن أن يحتوي على مسافتين متتاليتين.")

                .MustAsync(async (command, name, token) => await _repository.IsNameUniqueAsync(name, command.SupplierId))
                .WithMessage("اسم المورد مسجل مسبقاً لمورد آخر في النظام.");

            RuleFor(x => x.Phone)
                .MaximumLength(20).WithMessage("رقم الهاتف يجب ألا يتجاوز 20 حرفاً.")
                .Matches(@"^[0-9+]+$").WithMessage("رقم الهاتف يجب أن يحتوي على أرقام وعلامة (+) فقط.")

                .MustAsync(async (command, phone, token) => await _repository.IsPhoneUniqueAsync(phone!, command.SupplierId))
                .WithMessage("رقم الهاتف مسجل لمورد آخر.")
                .When(x => !string.IsNullOrEmpty(x.Phone));
        }
    }
}
