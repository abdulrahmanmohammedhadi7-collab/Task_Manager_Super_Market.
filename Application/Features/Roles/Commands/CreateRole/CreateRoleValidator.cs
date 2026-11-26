using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;

namespace Application.Features.Roles.Commands.CreateRole
{
    public class CreateRoleValidator : AbstractValidator<CreateRoleCommand>
    {
        private readonly IGenericRepository<Role> _roleRepo;

        public CreateRoleValidator(IGenericRepository<Role> roleRepository)
        {
            _roleRepo = roleRepository;

            CascadeMode = CascadeMode.StopOnFirstFailure;


            RuleFor(x => x.RoleName)
                .NotEmpty().WithMessage("اسم الدور الوظيفي مطلوب.")
                .Must(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length >= 3)
                .WithMessage("اسم الدور يجب أن يحتوي على 3 أحرف حقيقية على الأقل.")
                .Must(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length <= 50)
                .WithMessage("اسم الدور يجب ألا يتجاوز 50 حرفاً.")
                .Must(n => n != null && !n.Contains("  "))
                .WithMessage("اسم الدور لا يجب أن يحتوي على مسافات مزدوجة.")
                .MustAsync(async (name, ct) => !await _roleRepo.AnyAsync(r => r.RoleName == name.Trim()))
                .WithMessage("اسم الدور الوظيفي مسجل مسبقاً.");

            RuleFor(x => x.PermissionIds)
                .NotEmpty().WithMessage("يجب اختيار صلاحية واحدة على الأقل للدور.")
                .Must(ids => ids.Distinct().Count() == ids.Count)
                .WithMessage("لا يمكن تكرار نفس الصلاحية في الطلب نفسه.");

            RuleForEach(x => x.PermissionIds)
                .GreaterThan(0).WithMessage("أحد أرقام الصلاحيات غير صالح.");
        }

    }
}