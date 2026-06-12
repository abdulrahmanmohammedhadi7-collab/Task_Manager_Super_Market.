using Application.Interfaces.Repositories;
using FluentValidation;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Features.Roles.Commands.CreateRole
{
    public class CreateRoleValidator : AbstractValidator<CreateRoleCommand>
    {
        private readonly IRoleRepository _roleRepository;

        public CreateRoleValidator(IRoleRepository roleRepository)
        {
            _roleRepository = roleRepository;


            RuleFor(v => v.RoleName)
                .NotEmpty().WithMessage("اسم الدور مطلوب.")
                .MinimumLength(3).WithMessage("يجب أن يكون اسم الدور 3 أحرف على الأقل.")
                .MaximumLength(50).WithMessage("لا يجب أن يتجاوز اسم الدور 50 حرفاً.")
                .Must(name => !name.StartsWith(" "))
                .WithMessage("لا يمكن أن يبدأ اسم الدور بمسافة.")
                .Must(name => !name.Contains("  "))
                .WithMessage("لا يمكن أن يحتوي اسم الدور على مسافتين متتاليتين.");

            RuleFor(v => v.RoleName)
                .MustAsync(BeUniqueRoleName)
                .WithMessage("اسم الدور مستخدم مسبقاً.");
        }

        private async Task<bool> BeUniqueRoleName(string roleName, CancellationToken cancellationToken)
        {
            return await _roleRepository.IsRoleNameUniqueAsync(roleName);
        }
    }
}