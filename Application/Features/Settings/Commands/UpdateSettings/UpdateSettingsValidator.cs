

using FluentValidation;

namespace Application.Features.Syttings.Commands.UpdateSettings
{
    public class UpdateSettingsValidator : AbstractValidator<UpdateSettingsCommand>
    {
        public UpdateSettingsValidator()
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.Items)
                .NotEmpty().WithMessage("يجب إرسال إعداد واحد على الأقل للتحديث.")
                .Must(items => items.Select(i => i.SettingKey.Trim().ToUpperInvariant()).Distinct().Count() == items.Count)
                .WithMessage("لا يمكن تكرار نفس مفتاح الإعداد في الطلب نفسه.");

            RuleForEach(x => x.Items).ChildRules(item =>
            {
                item.RuleFor(i => i.SettingKey)
                    .NotEmpty().WithMessage("مفتاح الإعداد مطلوب.")
                    .MaximumLength(50).WithMessage("مفتاح الإعداد يجب ألا يتجاوز 50 حرفاً.");

                item.RuleFor(i => i.SettingValue)
                    .NotEmpty().WithMessage("قيمة الإعداد لا يمكن أن تكون فارغة.")
                    .Must(v => !string.IsNullOrWhiteSpace(v))
                    .WithMessage("قيمة الإعداد لا يمكن أن تكون مسافات فقط.");

                item.RuleFor(i => i.Description)
                    .MaximumLength(250).WithMessage("الوصف يجب ألا يتجاوز 250 حرفاً.")
                    .When(i => !string.IsNullOrEmpty(i.Description));
            });
        }
    }
}
