using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;

namespace Application.Features.Users.Commands.CreateUser
{
    public class CreateUserValidator : AbstractValidator<CreateUserCommand>
    {
        private readonly IGenericRepository<User> _userRepository;

        public CreateUserValidator(IGenericRepository<User> userRepository)
        {
            _userRepository = userRepository;

             CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(v => v.Username)
                .NotEmpty().WithMessage("اسم المستخدم مطلوب.")
                .Must(name => name.Trim().Length >= 3)
                .WithMessage("اسم المستخدم يجب أن يكون 3 أحرف على الأقل.")

                .MaximumLength(50).WithMessage("اسم المستخدم يجب ألا يتجاوز 50 حرفاً.")
                .Must(u => !u.Contains("  ")).WithMessage("اسم المستخدم لا يمكن أن يحتوي على مسافتين متتاليتين.");

            RuleFor(x => x.Username)
                .MustAsync(async (name, ct) => !await _userRepository.AnyAsync(u => u.Username == name.Trim()))
                .WithMessage("اسم المستخدم مستخدم بالفعل، يرجى اختيار اسم مستخدم آخر.")
                .When(x => !string.IsNullOrWhiteSpace(x.Username));

            RuleFor(v => v.Password)
              .NotEmpty().WithMessage("كلمة المرور مطلوبة.")
              .Must(p => p.Trim().Length >= 6).WithMessage("كلمة المرور يجب أن تتكون من 6 خانات على الأقل.")
              .Must(p => !p.Any(char.IsWhiteSpace)).WithMessage("كلمة المرور لا يمكن أن تحتوي على مسافات .")
              .MaximumLength(256).WithMessage(" كلمة السر يجب الا يتجاوز 256 حرفا");

            RuleFor(x => x.RoleIds)
            .NotEmpty().WithMessage("يجب اختيار دور وظيفي واحد على الأقل للمستخدم.")
            .Must(ids => ids.Distinct().Count() == ids.Count)
            .WithMessage("لا يمكن تكرار نفس الدور الوظيفي في الطلب نفسه.");

            RuleForEach(x => x.RoleIds)
                .GreaterThan(0).WithMessage("أحد أرقام الأدوار المختارة غير صالح.");
        
    }
   
    }
}