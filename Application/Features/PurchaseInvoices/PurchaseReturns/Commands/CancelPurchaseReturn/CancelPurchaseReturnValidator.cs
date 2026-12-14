using FluentValidation;

namespace Application.Features.PurchaseInvoices.PurchaseReturns.Commands.CancelPurchaseReturn
{
    public class CancelPurchaseReturnValidator : AbstractValidator<CancelPurchaseReturnCommand>
    {
        public CancelPurchaseReturnValidator()
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.PurchaseReturnId)
                .GreaterThan(0).WithMessage("رقم مرتجع المشتريات غير صالح.");

            RuleFor(x => x.Reason)
                .MaximumLength(500).WithMessage("سبب الإلغاء يجب ألا يتجاوز 500 حرف.")
                .When(x => !string.IsNullOrEmpty(x.Reason));
        }
    }
}