using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;

namespace Application.Features.Users.Commands.UpdateUser
{

    public class UpdateUserValidator : AbstractValidator<UpdateUserCommand>
    {
        private readonly IGenericRepository<User> _userRepo;
        public UpdateUserValidator(IGenericRepository<User> userRepo)
        {
            _userRepo = userRepo;

            // 🌟  التوقف عند أول خطأ لكي لا نرهق الداتابيز
            CascadeMode = CascadeMode.StopOnFirstFailure;


            RuleFor(x => x.UserId)
                .GreaterThan(0).WithMessage("رقم المستخدم غير صالح.");

            RuleFor(x => x.Username)
                .NotEmpty().WithMessage("اسم المستخدم مطلوب.")
                .Must(u => !string.IsNullOrWhiteSpace(u) && u.Trim().Length >= 3)
                .WithMessage("اسم المستخدم يجب أن يحتوي على 3 أحرف حقيقية على الأقل.")
                .Must(u => !string.IsNullOrWhiteSpace(u) && u.Trim().Length <= 50)
                .WithMessage("اسم المستخدم يجب ألا يتجاوز 50 حرفاً.")
                .Must(u => u != null && !u.Contains("  "))
                .WithMessage("اسم المستخدم لا يجب أن يحتوي على مسافات مزدوجة متتالية.");

            RuleFor(x => x)
                .MustAsync(async (cmd, ct) => !await _userRepo.AnyAsync(
                    u => u.UserId != cmd.UserId && u.Username == cmd.Username.Trim()))
                .WithMessage("اسم المستخدم مسجل لمستخدم آخر مسبقاً.")
                .When(x => x.UserId > 0 && !string.IsNullOrWhiteSpace(x.Username));

            RuleFor(x => x.RoleIds)
                .NotEmpty().WithMessage("يجب أن يمتلك المستخدم دوراً وظيفياً واحداً على الأقل.")
                .Must(ids => ids.Distinct().Count() == ids.Count)
                .WithMessage("لا يمكن تكرار نفس الدور الوظيفي في الطلب نفسه.");

            RuleForEach(x => x.RoleIds)
                .GreaterThan(0).WithMessage("أحد أرقام الأدوار المختارة غير صالح.");
        }

    }
}