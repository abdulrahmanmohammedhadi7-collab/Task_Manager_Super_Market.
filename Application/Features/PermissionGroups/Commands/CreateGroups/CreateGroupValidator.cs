using Application.Interfaces.Repositories;
using FluentValidation;


    namespace Application.Features.PermissionGroups.Commands.CreateGroups
    {
        public class CreateGroupValidator : AbstractValidator<CreateGroupCommand>
        {
            private readonly IPermissionGroupRepository _repo;

            public CreateGroupValidator(IPermissionGroupRepository repo)
            {
                _repo = repo;

                RuleFor(x => x.GroupName)
                    .NotEmpty().WithMessage("اسم المجموعة مطلوب.")
                    .MinimumLength(3).WithMessage("\"يجب أن يحتوي اسم المجموعة على 3 أحرف على الأقل.")
                    .MaximumLength(50).WithMessage("يجب ألا يتجاوز اسم المجموعة 50 حرفاً")
                    .Must(n => !n.Contains("  "))
                        .WithMessage("اسم المجموعة يحتوي على مسافات غير صالحة.")
                    .MustAsync(BeUniqueGroupName)
                        .WithMessage("اسم المجموعة مستخدم مسبقاً.");

                RuleFor(x => x.DisplayOrder)
                    .GreaterThanOrEqualTo(0)
                    .WithMessage("ترتيب العرض يجب أن يكون 0 أو أكبر.");
            }

            private async Task<bool> BeUniqueGroupName(string name, CancellationToken ct)
            {
                return await _repo.IsGroupNameUniqueAsync(name);
            }
        }
    }


