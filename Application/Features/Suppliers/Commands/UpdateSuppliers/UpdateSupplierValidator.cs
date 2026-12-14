using Application.Interfaces.Persistence;
using FluentValidation;

namespace Application.Features.Suppliers.Commands.UpdateSuppliers
{
    public class UpdateSupplierValidator : AbstractValidator<UpdateSupplierCommand>
    {
        private readonly ISupplierRepository _repository;

        public UpdateSupplierValidator(ISupplierRepository repository)
        {
            _repository = repository;


            CascadeMode = CascadeMode.StopOnFirstFailure;


            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("اسم المورد مطلوب.")
                .Must(n => n.Trim().Length >= 3).WithMessage("اسم المورد يجب أن يتكون من 3 أحرف حقيقية على الأقل.")
                 .Must(n => n.Trim().Length <= 150)
                .WithMessage("اسم المورد يجب ألا يتجاوز 150 حرفاً.")
                .Must(name => !name.Contains("  ")).WithMessage("اسم المورد لا يمكن أن يحتوي على مسافتين متتاليتين.");

            RuleFor(x => x)
                .MustAsync(async (cmd, ct) => !await _repository.AnyAsync(s => s.Name == cmd.Name.Trim() && s.SupplierId != cmd.SupplierId))
                .When(cmd => !string.IsNullOrWhiteSpace(cmd.Name))
                .WithName("Name")
                .WithMessage("اسم المورد مسجل مسبقاً.");

            RuleFor(x => x.DefaultCurrencyId)
                .GreaterThan(0).WithMessage("رقم العمله يجب ان يكون رقم صحيحا اكبر من الصفر");

            RuleFor(x => x.SupplierId).GreaterThan(0) 
                .WithMessage("رقم المورد يجب ان يكون رقم صحيحا اكبر من الصفر");

            RuleFor(x => x.Notes).MaximumLength(1000)
                .WithMessage("الملاحظات يجب ألا تتجاوز 1000 حرفاً.");


            RuleFor(x => x.Phone)
              .Must(IsValidPhoneNumber)
              .WithMessage("رقم الهاتف غير صالح. (اليمن: الجوال 9 أرقام، الأرضي 8 أرقام، والخليج يبدأ بـ +).")
              .When(x => !string.IsNullOrWhiteSpace(x.Phone));


            RuleFor(x => x)
               .MustAsync(async (cmd, ct) => !await _repository.AnyAsync(s => s.Phone == cmd.Phone!.Trim() && s.SupplierId != cmd.SupplierId))
               .WithMessage("رقم الهاتف مسجل لمورد آخر.")
               .When(x => !string.IsNullOrWhiteSpace(x.Phone));
        }
        private bool IsValidPhoneNumber(string? phone)
        {
            if (string.IsNullOrWhiteSpace(phone)) return true;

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
