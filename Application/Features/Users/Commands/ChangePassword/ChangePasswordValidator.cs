using FluentValidation;

namespace Application.Features.Users.Commands.ChangePassword;

public class ChangePasswordValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordValidator()
    {
        RuleFor(x => x.CurrentPassword)
            .NotEmpty().WithMessage("كلمة المرور الحالية مطلوبة.");

        RuleFor(x => x.NewPassword)
            .NotEmpty().WithMessage("كلمة المرور الجديدة مطلوبة.")
            .MinimumLength(6).WithMessage("كلمة المرور الجديدة يجب أن تتكون من 6 أحرف على الأقل.")
            .MaximumLength(64).WithMessage("كلمة المرور الجديدة يجب ألا تتجاوز 64 حرفاً.")
            .NotEqual(x => x.CurrentPassword).WithMessage("كلمة المرور الجديدة يجب أن تختلف عن كلمة المرور الحالية.");

        RuleFor(x => x.ConfirmNewPassword)
            .Equal(x => x.NewPassword).WithMessage("تأكيد كلمة المرور غير مطابق لكلمة المرور الجديدة.");
    }
}