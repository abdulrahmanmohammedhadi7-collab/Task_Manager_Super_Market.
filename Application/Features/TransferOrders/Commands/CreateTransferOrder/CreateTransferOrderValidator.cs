

using FluentValidation;

namespace Application.Features.TransferOrders.Commands.CreateTransferOrder
{
    public class CreateTransferOrderValidator : AbstractValidator<CreateTransferOrderCommand>
    {
        public CreateTransferOrderValidator()
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.IdempotencyKey)
                .NotEmpty()
                .WithMessage("مفتاح منع التكرار (IdempotencyKey) مطلوب.");

            RuleFor(x => x.FromLocationId)
                .GreaterThan(0)
                .WithMessage("يجب اختيار الموقع المرسِل.");

            RuleFor(x => x.ToLocationId)
                .GreaterThan(0)
                .WithMessage("يجب اختيار الموقع المستلِم.");

            RuleFor(x => x)
                .Must(x => x.FromLocationId != x.ToLocationId)
                .WithMessage("لا يمكن التحويل من موقع إلى نفس الموقع.")
                .When(x => x.FromLocationId > 0 && x.ToLocationId > 0);

            RuleFor(x => x.Notes)
                .MaximumLength(1000)
                .WithMessage("الملاحظات يجب ألا تتجاوز 1000 حرف.")
                .When(x => !string.IsNullOrEmpty(x.Notes));

            RuleFor(x => x.Items)
                .NotEmpty().WithMessage("يجب إضافة صنف واحد على الأقل للتحويل.")
                .Must(items => items.Select(i => i.UnitId).Distinct().Count() == items.Count)
                .WithMessage("لا يمكن تكرار نفس وحدة الصنف أكثر من مرة في نفس إذن التحويل.");

            RuleForEach(x => x.Items).ChildRules(item =>
            {
                item.RuleFor(i => i.UnitId)
                    .GreaterThan(0)
                    .WithMessage("رقم وحدة الصنف غير صالح.");

                item.RuleFor(i => i.Quantity)
                    .GreaterThan(0m)
                    .WithMessage("الكمية المحولة يجب أن تكون أكبر من الصفر.");
            });
        }
    }
}
