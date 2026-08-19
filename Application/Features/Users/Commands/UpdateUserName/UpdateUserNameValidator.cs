using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using FluentValidation;

namespace Application.Features.Users.Commands.UpdateUser
{
   
    public class UpdateUserValidator : AbstractValidator<UpdateUserCommand>
    {
        private readonly IGenericRepository<User> _userRepository;
        public UpdateUserValidator(IGenericRepository<User> userRepository)
        {
            _userRepository = userRepository;

            // 🌟  التوقف عند أول خطأ لكي لا نرهق الداتابيز
            CascadeMode = CascadeMode.StopOnFirstFailure;


            RuleFor(v => v.UserIdToUpdate)
            .GreaterThan(0)
            .WithMessage("رقم المستخدم غير صالح.");

            RuleFor(v => v.Username)
               .NotEmpty().WithMessage("اسم المستخدم مطلوب.")
               .Must(name => name.Trim().Length >= 3)
               .WithMessage("اسم المستخدم يجب أن يكون 3 أحرف على الأقل.")
               .MaximumLength(50).WithMessage("اسم المستخدم يجب ألا يتجاوز 50 حرفاً.")
               .Must(u => !u.Contains("  ")).WithMessage("اسم المستخدم لا يمكن أن يحتوي على مسافتين متتاليتين.");


            RuleFor(x => x)
                .MustAsync(async (cmd, ct) => !await _userRepository.AnyAsync(u =>
                     u.Username == cmd.Username && u.UserId != cmd.UserIdToUpdate))
                .WithMessage("اسم المستخدم مستخدم بالفعل، يرجى اختيار اسم مستخدم آخر."); 

        }
     
    }

}