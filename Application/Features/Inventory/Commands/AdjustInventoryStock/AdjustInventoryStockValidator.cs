using FluentValidation;


namespace Application.Features.Inventory.Commands.AdjustInventoryStock
{
    public class AdjustInventoryStockValidator : AbstractValidator<AdjustInventoryStockCommand>
    {
        public AdjustInventoryStockValidator()
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.LocationId)
                .GreaterThan(0).WithMessage("يجب اختيار موقع/مخزن صالح.");

            RuleFor(x => x.UnitId)
                .GreaterThan(0).WithMessage("يجب اختيار وحدة منتج صالحة.");

            RuleFor(x => x.QuantityChange)
                .NotEqual(0m).WithMessage("كمية التسوية لا يمكن أن تساوي الصفر (موجب للزيادة أو سالب للعجز/الإتلاف).");

            RuleFor(x => x.ReasonTypeId)
                .GreaterThan(0).WithMessage("يجب اختيار سبب التسوية الجردية.");

            RuleFor(x => x.Notes)
                .NotEmpty().WithMessage("يجب كتابة سبب وتفاصيل التسوية الجردية أو الإتلاف للرقابة.")
                .Must(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length >= 3)
                .WithMessage("الملاحظة يجب أن تحتوي على 3 أحرف على الأقل.")
                .MaximumLength(300).WithMessage("الملاحظة يجب ألا تتجاوز 300 حرف.");
        }
    }
}
