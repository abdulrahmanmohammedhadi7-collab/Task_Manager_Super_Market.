using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;

namespace Application.Features.PurchaseInvoices.Commands.CancelPurchaseInvoice
{
    public class CancelPurchaseInvoiceValidator : AbstractValidator<CancelPurchaseInvoiceCommand>
    {
        private readonly IGenericRepository<PurchaseInvoice> _invoiceRepo;

        public CancelPurchaseInvoiceValidator(IGenericRepository<PurchaseInvoice> invoiceRepo)
        {
            _invoiceRepo = invoiceRepo;

            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.InvoiceId)
                .GreaterThan(0).WithMessage("رقم فاتورة المشتريات غير صالح.")
                .MustAsync(async (id, ct) => await _invoiceRepo.AnyAsync(i => i.InvoiceId == id))
                .WithMessage("فاتورة المشتريات المطلوبة غير موجودة.");

            RuleFor(x => x.Reason)
                .MaximumLength(500).WithMessage("سبب الإلغاء يجب ألا يتجاوز 500 حرف.")
                .When(x => !string.IsNullOrEmpty(x.Reason));
        }
    }
}
