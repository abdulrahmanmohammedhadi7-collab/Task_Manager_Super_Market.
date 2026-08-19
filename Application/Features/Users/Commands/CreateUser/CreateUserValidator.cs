using Application.Interfaces;
using Domain.Entities;
using FluentValidation;

namespace Application.Features.Users.Commands.CreateUser
{
    public class CreateUserValidator : AbstractValidator<CreateUserCommand>
    {
        private readonly IGenericRepository<User> _userRepository;

        public CreateUserValidator(IGenericRepository<User> userRepository)
        {
            _userRepository = userRepository;

            // 🌟  التوقف عند أول خطأ لكي لا نرهق الداتابيز
            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(v => v.Username)
                .NotEmpty().WithMessage("اسم المستخدم مطلوب.")
                .Must(name => name.Trim().Length >= 3)
                .WithMessage("اسم المستخدم يجب أن يكون 3 أحرف على الأقل.")

                .MaximumLength(50).WithMessage("اسم المستخدم يجب ألا يتجاوز 50 حرفاً.")
                .Must(u => !u.Contains("  ")).WithMessage("اسم المستخدم لا يمكن أن يحتوي على مسافتين متتاليتين.");

            RuleFor(x => x.Username)
                .MustAsync(async (name, ct) => !await _userRepository.AnyAsync(u => u.Username == name))
                .WithMessage("اسم المستخدم مستخدم بالفعل، يرجى اختيار اسم مستخدم آخر.");

            RuleFor(v => v.Password)
              .NotEmpty().WithMessage("كلمة المرور مطلوبة.")
              .Must(p => p.Trim().Length >= 6).WithMessage("كلمة المرور يجب أن تتكون من 6 خانات على الأقل.")
              .Must(p => !p.Any(char.IsWhiteSpace)).WithMessage("كلمة المرور لا يمكن أن تحتوي على مسافات .")
              .MaximumLength(256).WithMessage(" كلمة السر يجب الا يتجاوز 256 حرفا");
        }
        /*
-- ==========================================
-- 1. جدول المستخدمين (Users) + بيانات النظام الأساسية
-- ==========================================
CREATE TABLE Users (
    UserID INT PRIMARY KEY IDENTITY(1,1),
    Username NVARCHAR(50) NOT NULL UNIQUE,
    PasswordHash NVARCHAR(256) NOT NULL, 

    1-يفحص ان كلمة السر المشفرة طولها 60 او اطول وهذا بيكون في قاعدة البيانات
    CONSTRAINT CHK_PasswordHash_MinLen CHECK (LEN(PasswordHash) >= 60),
    2-يحذف المسافات من البداية والنهاية ثم يتاكد ان الاسم لا يقل عن 3 احرف ولا يسمح بمسافتين متتاليتين
    CONSTRAINT CK_Username_Clean CHECK (
        ((len(ltrim(rtrim([Username])))>=(3) AND NOT [Username] like ' %' AND NOT [Username] like '% ' AND NOT [Username] like '%  %'))
    3-عند اي عملية تعطيل لمستخدم يجب معرفة من عطله ومتى
    CONSTRAINT CK_Users_Deactivation CHECK (
        IsActive = 1 OR (IsActive = 0 AND DeactivatedByUserID IS NOT NULL AND DeactivatedDate IS NOT NULL)
    )
);
GO

-- تريجرات حماية مستخدم النظام عند عملية الحذف او التعطيل
CREATE TRIGGER TRG_ProtectSystemUser
ON Users INSTEAD OF DELETE AS
BEGIN
    IF EXISTS (SELECT 1 FROM deleted WHERE UserID = 1)
        RAISERROR('The SYSTEM user cannot be deleted.', 16, 1);
    ELSE
        DELETE FROM Users WHERE UserID IN (SELECT UserID FROM deleted);
END;
GO

CREATE TRIGGER TRG_ProtectSystemUser_SoftDelete
ON Users AFTER UPDATE
AS
BEGIN
    IF EXISTS (SELECT 1 FROM inserted WHERE UserID = 1 AND IsActive = 0)
    BEGIN
        RAISERROR('The SYSTEM user cannot be deactivated.', 16, 1);
        ROLLBACK TRANSACTION;
    END
END;
GO*/
    }
}