using Application.Interfaces.Repositories;
using FluentValidation;

namespace Application.Features.PermissionGroups.Commands.UpdateGroup
{
    public class UpdateGroupValidator : AbstractValidator<UpdateGroupCommand>
    {
        private readonly IPermissionGroupRepository _repo;

        public UpdateGroupValidator(IPermissionGroupRepository repo)
        {
            _repo = repo;

            RuleFor(x => x.GroupId)
                .GreaterThan(0)
                .WithMessage("معرف المجموعة غير صالح.");

            RuleFor(x => x.GroupName)
                .NotEmpty()
                .WithMessage("اسم المجموعة مطلوب.")
                .MinimumLength(3)
                .WithMessage("يجب أن يحتوي اسم المجموعة على 3 أحرف على الأقل.")
                .MaximumLength(50)
                .WithMessage("يجب ألا يتجاوز اسم المجموعة 50 حرفاً.")
                .Must(name => !name.Contains("  "))
                .WithMessage("اسم المجموعة يحتوي على مسافات غير صالحة.");

            RuleFor(x => x.DisplayOrder)
                .GreaterThanOrEqualTo(0)
                .WithMessage("ترتيب العرض يجب أن يكون 0 أو أكبر.");

            RuleFor(x => x)
                .MustAsync(BeUniqueGroupName)
                .WithName(nameof(UpdateGroupCommand.GroupName))
                .WithMessage("اسم المجموعة مستخدم مسبقاً.");
        }

        private async Task<bool> BeUniqueGroupName(
            UpdateGroupCommand command,
            CancellationToken cancellationToken)
        {
            return await _repo.IsGroupNameUniqueAsync(
                command.GroupName,
                command.GroupId);
        }
    }
}