using Application.Interfaces.Repositories;
using FluentValidation;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Features.Users.Commands.DeactivateUser
{
    public class DeactivateUserValidator : AbstractValidator<DeactivateUserCommand>
    {
        private readonly IUserRepository _userRepository;

        public DeactivateUserValidator(IUserRepository userRepository)
        {
            _userRepository = userRepository;

            RuleFor(x => x.UserIdToDeactivate)
            .GreaterThan(0)
            .WithMessage("رقم المستخدم غير صالح.");

            RuleFor(x => x.UserIdToDeactivate)
           .NotEqual(1)
           .WithMessage("لا يمكن تعطيل مستخدم النظام الأساسي.");


        }

      
    }
}