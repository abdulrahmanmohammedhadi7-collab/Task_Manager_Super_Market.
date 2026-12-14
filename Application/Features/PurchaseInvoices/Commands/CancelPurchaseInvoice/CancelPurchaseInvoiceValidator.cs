using FluentValidation;

namespace Application.Features.PurchaseInvoices.Commands.CancelPurchaseInvoice
{
    public class CancelPurchaseInvoiceValidator : AbstractValidator<CancelPurchaseInvoiceCommand>
    {
        public CancelPurchaseInvoiceValidator()
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.InvoiceId)
                .GreaterThan(0).WithMessage("رقم فاتورة المشتريات غير صالح.");

            RuleFor(x => x.Reason)
                .MaximumLength(500).WithMessage("سبب الإلغاء يجب ألا يتجاوز 500 حرف.")
                .When(x => !string.IsNullOrEmpty(x.Reason));
        }
    }
}