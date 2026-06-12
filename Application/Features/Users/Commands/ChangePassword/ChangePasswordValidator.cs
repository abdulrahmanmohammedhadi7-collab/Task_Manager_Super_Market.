using FluentValidation;

namespace Application.Features.Users.Commands.ChangePassword;

public class ChangePasswordValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordValidator()
    {
        RuleFor(x => x.OldPassword)
            .NotEmpty().WithMessage("كلمة المرور الحالية مطلوبة.");

        RuleFor(x => x.NewPassword)
            .NotEmpty().WithMessage("كلمة المرور الجديدة مطلوبة.")
            .MinimumLength(6).WithMessage("يجب أن تتكون كلمة المرور الجديدة من 6 خانات على الأقل.")
            .NotEqual(x => x.OldPassword).WithMessage("كلمة المرور الجديدة يجب أن تكون مختلفة عن الحالية.");
    }
}