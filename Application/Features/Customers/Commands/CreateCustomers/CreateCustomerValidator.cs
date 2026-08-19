using Application.Interfaces;
using FluentValidation;


namespace Application.Features.Customers.Commands.CreateCustomers
{
    public class CreateCustomerValidator : AbstractValidator<CreateCustomerCommand>
    {
        private readonly ICustomerRepository _repo;

        public CreateCustomerValidator(ICustomerRepository repo)
        {
            _repo = repo;

            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("اسم العميل مطلوب.")
                .Must(name => name.Trim().Length >= 3)
                .WithMessage("اسم العميل يجب أن يحتوي على 3 أحرف حقيقية على الأقل.")

                .MaximumLength(150)
                .WithMessage("اسم العميل يجب ألا يتجاوز 150 حرفاً.")

                .Must(name => name != null && !name.Contains("  "))
                .WithMessage("اسم العميل لا يجب أن يحتوي على مسافات مزدوجة متتالية.")

                .MustAsync(async (name, ct) => !await _repo.AnyAsync(c => c.Name == name.Trim()))
                .WithMessage("اسم العميل مسجل مسبقاً.");

            RuleFor(x => x.Phone)
               .NotEmpty().WithMessage("رقم الجوال مطلوب")
               .Must(IsValidPhoneNumber)
               .WithMessage("رقم الهاتف غير صالح. (اليمن: الجوال 9 أرقام، الأرضي 8 أرقام، والخليج يبدأ بـ +).")
               .When(x => !string.IsNullOrWhiteSpace(x.Phone));


            RuleFor(x => x.Phone)
                .MustAsync(async (phone, ct) => string.IsNullOrEmpty(phone) || !await _repo.AnyAsync(c => c.Phone == phone.Trim()))
                .WithMessage("رقم الهاتف مسجل لعميل آخر.");

            RuleFor(x => x.CreditLimitYER).GreaterThanOrEqualTo(0).WithMessage("الحد الائتماني لا يمكن أن يكون سالباً.");
            RuleFor(x => x.CreditLimitSAR).GreaterThanOrEqualTo(0).WithMessage("الحد الائتماني لا يمكن أن يكون سالباً.");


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

        /*CREATE TABLE Customers (
    CustomerID INT PRIMARY KEY IDENTITY(1,1), 
    Name NVARCHAR(150) NOT NULL, 
    Phone NVARCHAR(9) NOT NULL UNIQUE, 

    -- القيود والشروط (Constraints):
    
    -- 1. منع تكرار اسم العميل
    CONSTRAINT UQ_Customer_Name UNIQUE (Name),
    
    -- 2. تنظيف وتحديد طول اسم العميل (3 حروف على الأقل وبدون مسافات خاطئة)
    CONSTRAINT CK_CustomerName_Length CHECK (LEN(LTRIM(RTRIM(Name))) >= 3),
    CONSTRAINT CK_Customer_Clean CHECK (Name NOT LIKE ' %' AND Name NOT LIKE '%  %'),
    
    -- 3. الحد الائتماني يجب ألا يكون بالسالب
    CONSTRAINT CK_CreditLimit_NonNegative CHECK (CreditLimitYER >= 0 AND CreditLimitSAR >= 0),
    
   -- 4. التأكد من أن الهاتف يحتوي على أرقام وعلامة + فقط
      CONSTRAINT [CK_CustomerPhone_Format] CHECK  ((NOT [Phone] like '%[^0-9+]%' AND NOT [Phone] like '%+%+%' AND (NOT [Phone] like '%+%' OR left([Phone],(1))='+') AND len(replace([Phone],'+',''))>=(8) AND len(replace([Phone],'+',''))<=(15)))
    
    -- 5. (الشرط العبقري): يمنع تعطيل العميل إذا كان حسابه غير مصفر
    CONSTRAINT CK_Customer_ActiveDebt CHECK (IsActive = 1 OR (CurrentBalanceYER = 0 AND CurrentBalanceSAR = 0)),
    
    -- 6. شرط التعطيل الآمن (تسجيل من قام بالتعطيل)
    CONSTRAINT CK_Customers_Deactivation CHECK (
        IsActive = 1 OR (IsActive = 0 AND DeactivatedByUserID IS NOT NULL AND DeactivatedDate IS NOT NULL)
    )
);
*/
    }
}
