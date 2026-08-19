using Application.Interfaces;
using FluentValidation;

namespace Application.Features.Customers.Commands.UpdateCustomers
{
    public class UpdateCustomerValidator : AbstractValidator<UpdateCustomerCommand>
    {
        private readonly ICustomerRepository _repo;

        public UpdateCustomerValidator(ICustomerRepository repo)
        {
            _repo = repo;


            CascadeMode = CascadeMode.StopOnFirstFailure;


            RuleFor(x => x.CustomerId)
                .GreaterThan(0).WithMessage("معرف العميل غير صالح.");

            RuleFor(x => x.Name)
                 .NotEmpty().WithMessage("اسم العميل مطلوب.")
                 .Must(name => name.Trim().Length >= 3)
                 .WithMessage("اسم العميل يجب أن يحتوي على 3 أحرف حقيقية على الأقل.")

                 .MaximumLength(150)
                 .WithMessage("اسم العميل يجب ألا يتجاوز 150 حرفاً.")

                .Must(name => name != null && !name.Contains("  "))
                .WithMessage("اسم العميل لا يجب أن يحتوي على مسافات مزدوجة متتالية.");

            RuleFor(x => x)
              .MustAsync(async (cmd, ct) => !await _repo.AnyAsync(c => c.Name == cmd.Name.Trim() && c.CustomerId != cmd.CustomerId))
              .WithName("Name")
              .WithMessage("اسم العميل مسجل مسبقاً.");


            RuleFor(x => x.Phone)
               .NotEmpty().WithMessage("رقم الجوال مطلوب")
               .Must(IsValidPhoneNumber)
               .WithMessage("رقم الهاتف غير صالح. (اليمن: الجوال 9 أرقام، الأرضي 8 أرقام، والخليج يبدأ بـ +).")
               .When(x => !string.IsNullOrWhiteSpace(x.Phone));

            RuleFor(x => x)
             .MustAsync(async (cmd, ct) => string.IsNullOrEmpty(cmd.Phone) || !await _repo.AnyAsync(c => c.Phone == cmd.Phone.Trim() && c.CustomerId != cmd.CustomerId))
             .WithName("Phone")
             .WithMessage("رقم الهاتف مسجل لعميل آخر.");

            RuleFor(x => x.CreditLimitYER)
                .GreaterThanOrEqualTo(0).WithMessage("الحد الائتماني بالريال اليمني لا يمكن أن يكون سالباً.");

            RuleFor(x => x.CreditLimitSAR)
                .GreaterThanOrEqualTo(0).WithMessage("الحد الائتماني بالريال السعودي لا يمكن أن يكون سالباً.");

         
        }
        private bool IsValidPhoneNumber(string? phone)
        {
            if (string.IsNullOrWhiteSpace(phone)) return false;

            var p = phone.Trim();

            // 1. التأكد من النظافة (أرقام וـ + פقط)
            if (!System.Text.RegularExpressions.Regex.IsMatch(p, @"^\+?[0-9]+$"))
                return false;

            // 2. إذا كان يبدأ بـ + (رقم دولي / خليجي)
            if (p.StartsWith("+"))
            {
                // الطول المعقول للدولي بين 10 וـ 15 مع الكود
                if (p.Length < 10 || p.Length > 15) return false;

                // مسموح רק לדول الخليج واليمن (أنت حددت الأكواد מسبقاً)
                string[] allowedCodes = { "+967", "+966", "+971", "+965", "+974", "+973", "+968" };
                return allowedCodes.Any(code => p.StartsWith(code));
            }

            // 3. إذا لم يبدأ بـ + (رقم يمني محلي)

            // א. الجوال اليمني (يبدأ بـ 7 ويكون طوله 9 בדיוק)
            if (p.StartsWith("7"))
            {
                return p.Length == 9;
            }

            // ب. الثابت اليمني (يبدأ بـ 0 וيكون طوله 8 בדיוק) - مثل 02، 01، 04
            if (p.StartsWith("0"))
            {
                return p.Length == 8;
            }

            // ج. رقم بدون מפתח (مرفوض)
            return false;
        }
    }
}
