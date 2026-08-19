using FluentValidation;
namespace Application.Features.Users.UserRoles.Commands.RevokeUserRoles
{
    public class RevokeUserRoleValidator : AbstractValidator<RevokeUserRoleCommand>
    {
        public RevokeUserRoleValidator()
        {
            RuleFor(x => x.UserId).GreaterThan(0).WithMessage("رقم المستخدم غير صالح.");
            RuleFor(x => x.RoleId).GreaterThan(0).WithMessage("رقم الدور غير صالح.");
        }
    }
}