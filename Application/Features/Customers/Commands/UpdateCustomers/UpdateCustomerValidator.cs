using Application.Interfaces;
using FluentValidation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Customers.Commands.UpdateCustomers
{
    public class UpdateCustomerValidator : AbstractValidator<UpdateCustomerCommand>
    {
        private readonly ICustomerRepository _repo;

        public UpdateCustomerValidator(ICustomerRepository repo)
        {
            _repo = repo;

            RuleFor(x => x.CustomerId)
                .GreaterThan(0)
                .WithMessage("معرف العميل غير صالح.");

            RuleFor(x => x.Name)
                .NotEmpty()
                .WithMessage("اسم العميل مطلوب.")
                .MinimumLength(3)
                .WithMessage("اسم العميل يجب أن يكون 3 أحرف على الأقل.")
                .Must(name => !name.StartsWith(" ") && !name.Contains("  "))
                .WithMessage("يوجد مسافات غير صالحة في الاسم.");

            RuleFor(x => x.Phone)
                .NotEmpty()
                .WithMessage("رقم الهاتف مطلوب.")
                .Length(9)
                .WithMessage("رقم الهاتف يجب أن يتكون من 9 أرقام.")
                .Matches(@"^\d+$")
                .WithMessage("رقم الهاتف يجب أن يحتوي على أرقام فقط.");

            RuleFor(x => x.CreditLimitYER)
                .GreaterThanOrEqualTo(0)
                .WithMessage("الحد الائتماني بالريال اليمني لا يمكن أن يكون سالباً.");

            RuleFor(x => x.CreditLimitSAR)
                .GreaterThanOrEqualTo(0)
                .WithMessage("الحد الائتماني بالريال السعودي لا يمكن أن يكون سالباً.");

            RuleFor(x => x)
                .MustAsync(async (cmd, ct) =>
                    await _repo.IsNameUniqueAsync(cmd.Name, cmd.CustomerId))
                .WithName("Name")
                .WithMessage("اسم العميل مسجل مسبقاً.");

            RuleFor(x => x)
                .MustAsync(async (cmd, ct) =>
                    await _repo.IsPhoneUniqueAsync(cmd.Phone, cmd.CustomerId))
                .WithName("Phone")
                .WithMessage("رقم الهاتف مسجل لعميل آخر.");
        }
    }
}
