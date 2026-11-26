

using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;

namespace Application.Features.PurchaseInvoices.PurchaseReturns.Commands.CancelPurchaseReturn
{
    public class CancelPurchaseReturnValidator : AbstractValidator<CancelPurchaseReturnCommand>
    {
        private readonly IGenericRepository<PurchaseReturn> _returnRepo;

        public CancelPurchaseReturnValidator(IGenericRepository<PurchaseReturn> returnRepo)
        {
            _returnRepo = returnRepo;

            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.PurchaseReturnId)
                .GreaterThan(0).WithMessage("رقم مرتجع المشتريات غير صالح.")
                .MustAsync(async (id, ct) => await _returnRepo.AnyAsync(r => r.PurchaseReturnId == id))
                .WithMessage("مرتجع المشتريات المطلوب غير موجود.");

            RuleFor(x => x.Reason)
                .MaximumLength(500).WithMessage("سبب الإلغاء يجب ألا يتجاوز 500 حرف.")
                .When(x => !string.IsNullOrEmpty(x.Reason));
        }
    }
}
