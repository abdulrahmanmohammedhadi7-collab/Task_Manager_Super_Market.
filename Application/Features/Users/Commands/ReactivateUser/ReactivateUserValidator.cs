using FluentValidation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Users.Commands.ReactivateUser;
public class ReactivateUserValidator : AbstractValidator<ReactivateUserCommand>
{
    public ReactivateUserValidator()
    {

        RuleFor(x => x.UserIdToReactivate)
        .GreaterThan(0)
        .WithMessage("رقم المستخدم غير صالح.");
    }
}
   

