using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;


namespace Application.Features.TransferOrders.Commands.CancelTransferOrder
{
    public class CancelTransferOrderValidator : AbstractValidator<CancelTransferOrderCommand>
    {
        private readonly ITransferOrderRepository _transferRepo;

        public CancelTransferOrderValidator(ITransferOrderRepository transferRepo)
        {
            _transferRepo = transferRepo;

            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.TransferId)
                .GreaterThan(0)
                .WithMessage("رقم إذن التحويل غير صالح.");

            RuleFor(x => x.Reason)
                .MaximumLength(500)
                .WithMessage("سبب الإلغاء يجب ألا يتجاوز 500 حرف.")
                .When(x => !string.IsNullOrEmpty(x.Reason));

            RuleFor(x => x.TransferId)
                .MustAsync(async (transferId, ct) => await _transferRepo.AnyAsync(t => t.TransferId == transferId))
                .WithMessage("إذن التحويل المخزني المطلوب غير موجود.")
                .When(x => x.TransferId > 0);
        }
    }
}
