using FluentValidation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Roles.Commands.AssingRolePermission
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

