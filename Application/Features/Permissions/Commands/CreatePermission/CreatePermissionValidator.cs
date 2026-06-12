using Application.Interfaces.Repositories;
using FluentValidation;

namespace Application.Features.Permissions.Commands.CreatePermission
{
    public class CreatePermissionValidator : AbstractValidator<CreatePermissionCommand>
    {
        private readonly IPermissionRepository _repo;

        public CreatePermissionValidator(IPermissionRepository repo)
        {
            _repo = repo;

            RuleFor(x => x.GroupId)
                .GreaterThan(0)
                .WithMessage("رقم المجموعة غير صالح.");

            RuleFor(x => x.PermissionCode)
                .NotEmpty()
                .WithMessage("كود الصلاحية مطلوب.")
                .Must(code => code == code.ToUpper())
                .WithMessage("كود الصلاحية يجب أن يكون بأحرف كبيرة فقط.")
                .Must(code => !code.Contains(" "))
                .WithMessage("كود الصلاحية لا يمكن أن يحتوي على مسافات.")
                .MustAsync(BeUniquePermissionCode)
                .WithMessage("كود الصلاحية هذا موجود مسبقاً.");
        }

        private async Task<bool> BeUniquePermissionCode(
            string permissionCode,
            CancellationToken cancellationToken)
        {
            return await _repo.IsPermissionCodeUniqueAsync(permissionCode);
        }
    }
}