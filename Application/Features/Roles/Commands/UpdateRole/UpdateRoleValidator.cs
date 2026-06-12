using Application.Interfaces.Repositories;
using FluentValidation;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Features.Roles.Commands.UpdateRole
{
    public class UpdateRoleValidator : AbstractValidator<UpdateRoleCommand>
    {
        private readonly IRoleRepository _roleRepository;

        public UpdateRoleValidator(IRoleRepository roleRepository)
        {
            _roleRepository = roleRepository;
            RuleFor(v => v.RoleId)
                .GreaterThan(0)
                .WithMessage("رقم الدور غير صالح.");

            RuleFor(v => v.RoleName)
                .NotEmpty().WithMessage("اسم الدور مطلوب.")
                .MinimumLength(3).WithMessage("يجب أن يكون اسم الدور 3 أحرف على الأقل.")
                .MaximumLength(50).WithMessage("لا يجب أن يتجاوز اسم الدور 50 حرفاً.")
                .Must(name => !name.StartsWith(" "))
                .WithMessage("لا يمكن أن يبدأ اسم الدور بمسافة.")
                .Must(name => !name.Contains("  "))
                .WithMessage("لا يمكن أن يحتوي اسم الدور على مسافتين متتاليتين.");

            RuleFor(v => v)
                .MustAsync(BeUniqueRoleNameExceptSelf)
                .WithName("RoleName")
                .WithMessage("اسم الدور مستخدم مسبقاً.");
        }

        private async Task<bool> BeUniqueRoleNameExceptSelf(UpdateRoleCommand command, CancellationToken cancellationToken)
        {
            return await _roleRepository.IsRoleNameUniqueAsync(command.RoleName, command.RoleId);
        }
    }
}