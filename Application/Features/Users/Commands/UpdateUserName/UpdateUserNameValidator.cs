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

            RuleFor(v => v.UserIdToUpdate)
         .GreaterThan(0)
         .WithMessage("رقم المستخدم غير صالح.");


            // 🟢 التحقق من اسم المستخدم
            RuleFor(v => v.Username)
              .NotEmpty().WithMessage("اسم المستخدم مطلوب ولا يمكن أن يكون فارغاً.")
              .MaximumLength(50).WithMessage("اسم المستخدم لا يمكن أن يتجاوز 50 حرفاً.")
              .MinimumLength(3).WithMessage("اسم المستخدم يجب أن يكون 3 أحرف على الأقل.")
              .Must(u => !string.IsNullOrEmpty(u) && !u.StartsWith(" ") && !u.EndsWith(" "))
              .WithMessage("اسم المستخدم لا يمكن أن يبدأ أو ينتهي بمسافة فارغة.")
              .Must(u => !string.IsNullOrEmpty(u) && !u.Contains("  "))
              .WithMessage("اسم المستخدم لا يمكن أن يحتوي على مسافتين متتاليتين.");

            RuleFor(v => v)
                .MustAsync(async (cmd, ct) => await _userRepository.IsUsernameUniqueAsync(cmd.Username, cmd.UserIdToUpdate))
                .WithName("Username")
                .WithMessage("اسم المستخدم هذا مسجل مسبقاً في النظام. الرجاء اختيار اسم آخر.");

        }
     
    }

}