using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using FluentValidation;

namespace Application.Features.Roles.Commands.UpdateRole
{
    public class UpdateRoleValidator : AbstractValidator<UpdateRoleCommand>
    {
        private readonly IGenericRepository<Role> _roleRepository;

        public UpdateRoleValidator(IGenericRepository<Role> roleRepository)
        {
            _roleRepository = roleRepository;

            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(v => v.RoleId)
                .GreaterThan(0)
                .WithMessage("رقم الدور غير صالح.");

            RuleFor(v => v.RoleName)
                .NotEmpty().WithMessage("اسم الدور مطلوب.")
                .Must(name => name.Trim().Length >= 3).WithMessage("يجب أن يكون اسم الدور 3 أحرف على الأقل.")

                .MaximumLength(50).WithMessage("لا يجب أن يتجاوز اسم الدور 50 حرفاً.")
                .Must(name => !name.Contains("  ")).WithMessage(" لا يمكن أن يحتوي اسم الدور على مسافتين متتاليتين.");

            RuleFor(x => x)
                .MustAsync(async (cmd, ct) => !await _roleRepository.AnyAsync(r => r.RoleName == cmd.RoleName.Trim() && r.RoleId != cmd.RoleId))
                .WithName("RoleName")
                .WithMessage("اسم الدور مستخدم مسبقاً.");
        }
    }
}