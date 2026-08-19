using Application.Features.Roles.RolePermissions.commands.RevokeRolePermission;
using FluentValidation;

public class RevokeRolePermissionValidator : AbstractValidator<RevokeRolePermissionCommand>
{
    public RevokeRolePermissionValidator()
    {
        RuleFor(x => x.RoleId).GreaterThan(0).WithMessage("رقم الدور غير صالح.");
        RuleFor(x => x.PermissionId).GreaterThan(0).WithMessage("رقم الصلاحية غير صالح.");
    }
}