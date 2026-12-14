using FluentValidation;

namespace Application.Features.Users.Commands.ResetPassword
{

    public class ResetPasswordValidator : AbstractValidator<ResetPasswordCommand>
    {
        public ResetPasswordValidator()
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.UserId)
                .GreaterThan(0).WithMessage("معرّف المستخدم غير صالح.");

            RuleFor(x => x.NewPassword)
                .NotEmpty().WithMessage("كلمة المرور الجديدة مطلوبة.")
                .Must(P => P.Trim().Length >= 6).WithMessage("يجب أن تتكون كلمة المرور الجديدة من 6 خانات على الأقل.");
        }
    }
}
