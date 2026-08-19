using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using FluentValidation;

namespace Application.Features.Roles.Commands.CreateRole
{
    public class CreateRoleValidator : AbstractValidator<CreateRoleCommand>
    {
        private readonly IGenericRepository<Role> _roleRepository;

        public CreateRoleValidator(IGenericRepository<Role> roleRepository)
        {
            _roleRepository = roleRepository;

            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(v => v.RoleName)
                .NotEmpty().WithMessage("اسم الدور مطلوب.")
                .Must(name => name.Trim().Length >= 3).WithMessage("يجب أن يكون اسم الدور 3 أحرف على الأقل.")
                .MaximumLength(50).WithMessage("لا يجب أن يتجاوز اسم الدور 50 حرفاً.")
                .Must(name => !name.Contains("  "))
                .WithMessage("لا يمكن أن يحتوي اسم الدور على مسافتين متتاليتين.");

            RuleFor(x => x.RoleName)
                .MustAsync(async (name, ct) => !await _roleRepository.AnyAsync(r => r.RoleName == name.Trim()))
                .WithMessage("اسم الدور مستخدم مسبقاً.");    
        }
        /*
          CREATE TABLE Roles (
    RoleID INT PRIMARY KEY IDENTITY(1,1),
    RoleName NVARCHAR(50) NOT NULL UNIQUE,

    -- القيود والشروط:
    1-يجب ان يكون طول اسم الدور اقل حاجه 3 احرف ومايكون فيه مسافات
    CONSTRAINT CK_RoleName_Length CHECK (LEN(LTRIM(RTRIM(RoleName))) >= 3),
    2- يمنع المسافة في بداية الاسم او نهايته او مسافتين بين النص
    CONSTRAINT CK_RoleName_Clean CHECK (RoleName NOT LIKE ' %' AND RoleName NOT LIKE '%  %'),

    CONSTRAINT CK_Roles_Deactivation CHECK (
        IsActive = 1 OR (IsActive = 0 AND DeactivatedByUserID IS NOT NULL AND DeactivatedDate IS NOT NULL)
    )
         );*/

    }
}