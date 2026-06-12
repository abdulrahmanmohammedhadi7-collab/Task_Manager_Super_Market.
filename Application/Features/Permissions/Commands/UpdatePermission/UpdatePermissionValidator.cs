using Application.Interfaces.Repositories;
using FluentValidation;

namespace Application.Features.Permissions.Commands.UpdatePermission
{
    public class UpdatePermissionValidator : AbstractValidator<UpdatePermissionCommand>
    {
        private readonly IPermissionRepository _repo;

        public UpdatePermissionValidator(IPermissionRepository repo)
        {
            _repo = repo;

            RuleFor(x => x.PermissionId)
                .GreaterThan(0)
                .WithMessage("رقم الصلاحية غير صالح.");

            RuleFor(x => x.GroupId)
                .GreaterThan(0)
                .WithMessage("رقم المجموعة غير صالح.");

            RuleFor(x => x.PermissionCode)
                .NotEmpty()
                .WithMessage("كود الصلاحية مطلوب.")
                .Must(code => code == code.ToUpper())
                .WithMessage("كود الصلاحية يجب أن يكون بأحرف كبيرة فقط.")
                .Must(code => !code.Contains(" "))
                .WithMessage("كود الصلاحية لا يمكن أن يحتوي على مسافات.");

            RuleFor(x => x)
                .MustAsync(BeUniquePermissionCode)
                .WithName(nameof(UpdatePermissionCommand.PermissionCode))
                .WithMessage("كود الصلاحية هذا موجود مسبقاً.");
        }

        private async Task<bool> BeUniquePermissionCode(
            UpdatePermissionCommand command,
            CancellationToken cancellationToken)
        {
            return await _repo.IsPermissionCodeUniqueAsync(
                command.PermissionCode,
                command.PermissionId);
        }
    }
}