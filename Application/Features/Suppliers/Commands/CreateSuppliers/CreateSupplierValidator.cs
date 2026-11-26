using Application.Interfaces.Persistence;
using FluentValidation;


namespace Application.Features.Suppliers.Commands.CreateSuppliers
{
    public class CreateSupplierValidator : AbstractValidator<CreateSupplierCommand>
    {
        public CreateSupplierValidator(ISupplierRepository repo)
        { 
            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("اسم المورد مطلوب.")
                .Must(name => name.Trim().Length >= 3)
                .WithMessage("اسم المورد يجب أن يحتوي على 3 أحرف حقيقية على الأقل.")

                .Must(n => n.Trim().Length <= 150)
                .WithMessage("اسم المورد يجب ألا يتجاوز 150 حرفاً.")

                .Must(name => name != null && !name.Contains("  "))
                .WithMessage("اسم المورد لا يجب أن يحتوي على مسافات مزدوجة متتالية.")

                .MustAsync(async (name, ct) => !await repo.AnyAsync(s => s.Name == name.Trim()))
                .WithMessage(x => $"اسم المورد '{x.Name.Trim()}' مسجل مسبقاً.");

            RuleFor(x => x.DefaultCurrencyId)
                .GreaterThan(0).WithMessage("رقم العمله يجب ان يكون رقم صحيحا اكبر من الصفر");


            RuleFor(x => x.Phone)
              .Must(IsValidPhoneNumber) 
              .WithMessage("رقم الهاتف غير صالح. (اليمن: الجوال 9 أرقام، الأرضي 8 أرقام، والخليج يبدأ بـ +).")
              .When(x => !string.IsNullOrWhiteSpace(x.Phone));


            RuleFor(x => x)
                .MustAsync(async (cmd, ct) =>
                    !await repo.AnyAsync(s => s.Phone == cmd.Phone!.Trim()))
                .WithMessage(cmd => $"رقم الهاتف '{cmd.Phone}' مسجل لمورد آخر.")
                .When(cmd => !string.IsNullOrWhiteSpace(cmd.Phone)); 


        }

        // 🌟 الدالة המخصصة (ممكن تضعها في Helper Class لتستخدمها للعملاء גם)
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

