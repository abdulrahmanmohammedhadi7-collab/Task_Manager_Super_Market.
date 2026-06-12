using Application.Interfaces.Repositories;
using FluentValidation;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Features.Users.Commands.UpdateUser
{
   
    public class UpdateUserValidator : AbstractValidator<UpdateUserCommand>
    {
        private readonly IUserRepository _userRepository;
        public UpdateUserValidator(IUserRepository userRepository)
        {
            _userRepository = userRepository;

            // 🟢 التحقق من اسم المستخدم
            RuleFor(v => v.Username)
                .NotEmpty()
                .WithMessage("اسم المستخدم مطلوب.")


                .MinimumLength(3)
                .WithMessage("اسم المستخدم يجب أن يكون 3 أحرف على الأقل.")

                .MaximumLength(50)
                .WithMessage("اسم المستخدم يجب ألا يتجاوز 50 حرفاً.")

                .Must(u => !u.Contains(" "))
                .WithMessage("اسم المستخدم لا يجب أن يحتوي على مسافات.");

            RuleFor(v => v.Username)
               .MustAsync(BeUniqueUsername)
               .WithMessage("اسم المستخدم مستخدم مسبقاً.");

            RuleFor(v => v.UserIdToUpdate)
           .GreaterThan(0)
           .WithMessage("رقم المستخدم غير صالح.");
        }
        private async Task<bool> BeUniqueUsername(string username, CancellationToken cancellationToken)
        {
            return await _userRepository.IsUsernameUniqueAsync(username);
        }
    }

}