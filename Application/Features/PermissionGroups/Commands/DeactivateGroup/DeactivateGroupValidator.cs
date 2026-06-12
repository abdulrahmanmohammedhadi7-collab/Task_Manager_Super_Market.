using FluentValidation;

namespace Application.Features.PermissionGroups.Commands.DeactivateGroup
{
    public class DeactivateGroupValidator : AbstractValidator<DeactivateGroupCommand>
    {
        public DeactivateGroupValidator()
        {
            RuleFor(x => x.GroupId)
                .GreaterThan(0)
                .WithMessage("معرف المجموعة غير صالح.");
        }
    }
}