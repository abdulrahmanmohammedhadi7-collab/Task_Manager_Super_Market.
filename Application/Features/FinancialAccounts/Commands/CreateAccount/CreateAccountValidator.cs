using Application.Interfaces;
using Domain.Entities;
using FluentValidation;


namespace Application.Features.FinancialAccounts.Commands.CreateAccount
{
    public class CreateAccountValidator : AbstractValidator<CreateAccountCommand>
    {
        public CreateAccountValidator(IGenericRepository<FinancialAccount> repo)
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.AccountTypeId)
               .GreaterThan(0).WithMessage("يجب اختيار نوع حساب صالح.");

            RuleFor(x => x.BaseCurrencyId)
                .GreaterThan(0).WithMessage("يجب اختيار نوع عمله صالح.");

            RuleFor(x => x.AccountName)
                .NotEmpty().WithMessage("اسم الحساب مطلوب.")
                .Must(n => n.Trim().Length >= 3).WithMessage("اسم الحساب يجب أن يكون 3 حروف على الأقل.")
                .MaximumLength(100).WithMessage("اسم الحساب يجب الا يتعدى 100 حرف")
                .Must(name => !name.Contains("  ")).WithMessage("اسم الحساب لا يجب أن يحتوي على مسافتين متتاليتين.");

            RuleFor(x => x.AccountName)
                .MustAsync(async (name, ct) => !await repo.AnyAsync(a => a.AccountName == name.Trim()))
                .WithMessage(x => $"اسم الحساب '{x.AccountName}' مستخدم مسبقاً.");
        }

        /*- ==========================================
-- 2. جدول الحسابات المالية / الخزائن (FinancialAccounts)
-- ==========================================
CREATE TABLE FinancialAccounts (
    AccountID INT PRIMARY KEY IDENTITY(1,1), 
    AccountName NVARCHAR(100) NOT NULL UNIQUE, -- اسم الخزينة/الحساب (مثال: صندوق الكاشير، حساب بنك التضامن)

    -- القيود:
    1- يمنع مسافتين متتاليتين ومسافه في بداية الاسم واقل اسم 3 احرف
        CONSTRAINT CK_FinancialAccount_Name_Clean CHECK (LEN(LTRIM(RTRIM(AccountName))) >= 3 AND AccountName NOT LIKE ' %' AND AccountName NOT LIKE '%  %');
    CONSTRAINT CK_FinancialAccounts_Deactivation CHECK (
        IsActive = 1 OR (IsActive = 0 AND DeactivatedByUserID IS NOT NULL AND DeactivatedDate IS NOT NULL)
    )
);
GO*/
    }
}
