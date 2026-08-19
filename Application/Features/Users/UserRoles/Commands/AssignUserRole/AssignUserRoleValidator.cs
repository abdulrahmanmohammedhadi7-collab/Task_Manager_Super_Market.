using FluentValidation;

namespace Application.Features.Users.UserRoles.Commands.AssignUserRole
{
    public class AssignUserRoleValidator : AbstractValidator<AssignUserRoleCommand>
    {
      
        public AssignUserRoleValidator()                    
        {
            

            RuleFor(x => x.UserId)
                .GreaterThan(0)
                .WithMessage("رقم المستخدم غير صالح.");

            RuleFor(x => x.RoleId)
                .GreaterThan(0)
                .WithMessage("رقم الدور غير صالح.");


        }
    }
}
