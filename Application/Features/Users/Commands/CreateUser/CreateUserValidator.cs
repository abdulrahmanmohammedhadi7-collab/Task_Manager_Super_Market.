using Application.Interfaces.Repositories;
using FluentValidation;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Features.Users.Commands.CreateUser
{
    public class CreateUserValidator : AbstractValidator<CreateUserCommand>
    {
        private readonly IUserRepository _userRepository;

        public CreateUserValidator(IUserRepository userRepository)
        {
            _userRepository = userRepository;
            RuleFor(v => v.Username)
       .NotEmpty().WithMessage("اسم المستخدم مطلوب.")
       .MinimumLength(3).WithMessage("اسم المستخدم يجب أن يكون 3 أحرف على الأقل.")
       .MaximumLength(50).WithMessage("اسم المستخدم يجب ألا يتجاوز 50 حرفاً.")

       .Must(u => !u.StartsWith(" ") && !u.EndsWith(" "))
       .WithMessage("اسم المستخدم لا يمكن أن يبدأ أو ينتهي بمسافة.")

       .Must(u => !u.Contains("  "))
       .WithMessage("اسم المستخدم لا يمكن أن يحتوي على مسافتين متتاليتين.");

            RuleFor(v => v.Username)
                .MustAsync(BeUniqueUsername)
                .WithMessage("اسم المستخدم مستخدم مسبقاً.");

            RuleFor(v => v.Password)
              .NotEmpty().WithMessage("كلمة المرور مطلوبة.")
              .MinimumLength(6).WithMessage("كلمة المرور يجب أن تتكون من 6 خانات على الأقل.");
        }
        

        private async Task<bool> BeUniqueUsername(string username, CancellationToken cancellationToken)
        {
            return await _userRepository.IsUsernameUniqueAsync(username);
        }
    }
}