using Application.Interfaces;
using FluentValidation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Customers.Commands.CreateCustomers
{
    public class CreateCustomerValidator : AbstractValidator<CreateCustomerCommand>
    {
        private readonly ICustomerRepository _repo;

        public CreateCustomerValidator(ICustomerRepository repo)
        {
            _repo = repo;

            RuleFor(x => x.Name)
                .NotEmpty()
                .MinimumLength(3).WithMessage("اسم العميل يجب أن يكون 3 أحرف على الأقل.")
                .Must(name => !name.StartsWith(" ") && !name.Contains("  ")).WithMessage("يوجد مسافات غير صالحة في الاسم.");

            RuleFor(x => x.Name)
                 .NotEmpty()
              .WithMessage("اسم العميل مطلوب .")
                .MustAsync(async (name, ct) => await _repo.IsNameUniqueAsync(name))
                .WithMessage("اسم العميل مسجل مسبقاً.");

            RuleFor(x => x.Phone)
              .NotEmpty()
              .WithMessage("رقم الهاتف مطلوب.")
              .Matches(@"^\d+$").WithMessage("رقم الهاتف يجب أن يحتوي على أرقام فقط.")
              .Length(9)
              .WithMessage("رقم الهاتف يجب أن يتكون من 9 أرقام.");

            RuleFor(x => x.Phone)
                .MustAsync(async (phone, ct) => await _repo.IsPhoneUniqueAsync(phone))
                .WithMessage("رقم الهاتف مسجل لعميل آخر.");

            RuleFor(x => x.CreditLimitYER).GreaterThanOrEqualTo(0).WithMessage("الحد الائتماني لا يمكن أن يكون سالباً.");
            RuleFor(x => x.CreditLimitSAR).GreaterThanOrEqualTo(0).WithMessage("الحد الائتماني لا يمكن أن يكون سالباً.");
        }
    }
}
