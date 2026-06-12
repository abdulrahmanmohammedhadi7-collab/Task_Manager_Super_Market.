using Application.Features.Users.Commands.UserLogin;
using FluentValidation;
namespace Application.Features.Users.Commands.Login
{
    public class LoginValidator : AbstractValidator<LoginCommand>
    {
        public LoginValidator()
        {
            RuleFor(x => x.Username).NotEmpty().WithMessage("اسم المستخدم مطلوب.");
            RuleFor(x => x.Password).NotEmpty().WithMessage("كلمة المرور مطلوبة.");
        }
    }
}