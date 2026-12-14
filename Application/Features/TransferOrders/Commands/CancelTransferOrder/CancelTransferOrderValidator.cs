using FluentValidation;

namespace Application.Features.TransferOrders.Commands.CancelTransferOrder
{
    public class CancelTransferOrderValidator : AbstractValidator<CancelTransferOrderCommand>
    {
        public CancelTransferOrderValidator()
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.TransferId)
                .GreaterThan(0)
                .WithMessage("رقم إذن التحويل غير صالح.");

            RuleFor(x => x.Reason)
                .MaximumLength(500)
                .WithMessage("سبب الإلغاء يجب ألا يتجاوز 500 حرف.")
                .When(x => !string.IsNullOrEmpty(x.Reason));
        }
    }
}