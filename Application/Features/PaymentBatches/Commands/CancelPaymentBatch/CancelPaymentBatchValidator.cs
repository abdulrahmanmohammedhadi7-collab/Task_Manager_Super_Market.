using FluentValidation;

namespace Application.Features.PaymentBatches.Commands.CancelPaymentBatch
{
    public class CancelPaymentBatchValidator : AbstractValidator<CancelPaymentBatchCommand>
    {
        public CancelPaymentBatchValidator()
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.PaymentBatchId)
                .GreaterThan(0).WithMessage("رقم سند السداد (الحزمة) غير صالح.");

            RuleFor(x => x.Reason)
                .MaximumLength(500).WithMessage("سبب الإلغاء يجب ألا يتجاوز 500 حرف.")
                .When(x => !string.IsNullOrEmpty(x.Reason));
        }
    }
}