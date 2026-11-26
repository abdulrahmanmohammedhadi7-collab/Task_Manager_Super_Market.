using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;

namespace Application.Features.Roles.Commands.UpdateRole
{
    public class UpdateRoleValidator : AbstractValidator<UpdateRoleCommand>
    {
        private readonly IGenericRepository<Role> _roleRepository;

        public UpdateRoleValidator(IGenericRepository<Role> roleRepository)
        {
            _roleRepository = roleRepository;

            CascadeMode = CascadeMode.StopOnFirstFailure;


            RuleFor(x => x.RoleId).GreaterThan(0).WithMessage("رقم الدور غير صالح.");

            RuleFor(x => x.RoleName)
                .NotEmpty().WithMessage("اسم الدور الوظيفي مطلوب.")
                .Must(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length >= 3)
                .WithMessage("اسم الدور يجب أن يحتوي على 3 أحرف حقيقية على الأقل.")
                .Must(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length <= 50)
                .WithMessage("اسم الدور يجب ألا يتجاوز 50 حرفاً.")
                .Must(n => n != null && !n.Contains("  "))
                .WithMessage("اسم الدور لا يجب أن يحتوي على مسافات مزدوجة.");

            RuleFor(x => x)
                .MustAsync(async (cmd, ct) => !await _roleRepository.AnyAsync(
                    r => r.RoleId != cmd.RoleId && r.RoleName == cmd.RoleName.Trim()))
                .WithMessage("اسم الدور الوظيفي مسجل لدور آخر مسبقاً.")
                .When(x => x.RoleId > 0 && !string.IsNullOrWhiteSpace(x.RoleName));

            RuleFor(x => x.PermissionIds)
                .NotEmpty().WithMessage("يجب اختيار صلاحية واحدة على الأقل للدور.")
                .Must(ids => ids.Distinct().Count() == ids.Count)
                .WithMessage("لا يمكن تكرار نفس الصلاحية في الطلب نفسه.");

            RuleForEach(x => x.PermissionIds).GreaterThan(0).WithMessage("أحد أرقام الصلاحيات غير صالح.");
        }
    }
    }
