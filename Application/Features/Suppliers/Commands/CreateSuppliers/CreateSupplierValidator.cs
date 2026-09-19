using Application.Interfaces;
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

                .MaximumLength(150)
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

    /*CREATE TABLE Suppliers (
SupplierID INT PRIMARY KEY IDENTITY(1,1), 

Name NVARCHAR(150) NOT NULL, 

-- الهاتف أصبح مرناً (يقبل أرقاماً دولية، ويسمح بالفراغ للموردين المؤقتين)
Phone NVARCHAR(20) NULL UNIQUE,     
Notes NVARCHAR(MAX) NULL, 

-- القيود والشروط (Constraints):

-- 1. منع تكرار اسم المورد
CONSTRAINT UQ_Supplier_Name UNIQUE (Name),


--2.منع تكرار الرقم
    .UQ_Suppliers_Phone_NotNull

-- 3. تنظيف اسم المورد (ألا يقل عن 3 حروف، وبدون مسافات مزدوجة)
CONSTRAINT CK_SupplierName_Length CHECK (LEN(LTRIM(RTRIM(Name))) >= 3),
CONSTRAINT CK_Supplier_Clean CHECK (Name NOT LIKE ' %' AND Name NOT LIKE '%  %'),


-- 4. التأكد من أن الهاتف يحتوي على أرقام وعلامة + فقط
CONSTRAINT  CK_SupplierPhone_Format CHECK (Phone IS NULL OR Phone NOT LIKE '%[^0-9+]%'),

-- 5. (حماية الديون): يمنع تعطيل المورد إذا كان له رصيد متبقي لم يُسدد!
CONSTRAINT CK_Supplier_ActiveDebt CHECK (IsActive = 1 OR (CurrentBalanceYER = 0 AND CurrentBalanceSAR = 0)),

-- 6. شرط التعطيل الآمن
CONSTRAINT CK_Suppliers_Deactivation CHECK (
    IsActive = 1 OR (IsActive = 0 AND DeactivatedByUserID IS NOT NULL AND DeactivatedDate IS NOT NULL)
)
);

*/
}

