using Application.Interfaces.Repositories;
using FluentValidation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Users.Commands.AssignUserRole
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
