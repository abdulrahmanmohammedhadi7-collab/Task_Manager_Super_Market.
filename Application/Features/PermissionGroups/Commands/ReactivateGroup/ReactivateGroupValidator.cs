using FluentValidation;
namespace Application.Features.PermissionGroups.Commands.ReactivateGroup
{
    public class ReactivateGroupValidator : AbstractValidator<ReactivateGroupCommand>
    {
        public ReactivateGroupValidator()
        {
            RuleFor(x => x.GroupId).GreaterThan(0).WithMessage("رقم المجموعة غير صالح.");
        }
    }
}