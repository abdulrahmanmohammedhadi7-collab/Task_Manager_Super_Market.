using FluentValidation;

namespace Application.Features.Roles.RolePermissions.commands.AssingRolePermission
{
    public class AssignRolePermissionValidator : AbstractValidator<AssignRolePermissionCommand>
    {
        public AssignRolePermissionValidator()
        {
            RuleFor(x => x.RoleId).GreaterThan(0).WithMessage("رقم الدور غير صالح.");
            RuleFor(x => x.PermissionId).GreaterThan(0).WithMessage("رقم الصلاحية غير صالح.");
        }
    }
}

