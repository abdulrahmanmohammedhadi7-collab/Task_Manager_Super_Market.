using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;


namespace Application.Features.PaymentBatches.Commands
{
    public class CancelPaymentBatchValidator : AbstractValidator<CancelPaymentBatchCommand>
    {
        private readonly IGenericRepository<PaymentBatch> _batchRepo;

        public CancelPaymentBatchValidator(IGenericRepository<PaymentBatch> batchRepo)
        {
            _batchRepo = batchRepo;

            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.PaymentBatchId)
                .GreaterThan(0).WithMessage("رقم سند السداد (الحزمة) غير صالح.")
                .MustAsync(async (id, ct) => await _batchRepo.AnyAsync(b => b.PaymentBatchID == id))
                .WithMessage("سند السداد المطلوب غير موجود.");

            RuleFor(x => x.Reason)
                .MaximumLength(500).WithMessage("سبب الإلغاء يجب ألا يتجاوز 500 حرف.")
                .When(x => !string.IsNullOrEmpty(x.Reason));
        }
    }
}
