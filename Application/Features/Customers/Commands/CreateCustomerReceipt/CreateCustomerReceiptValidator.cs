
using Domain.Constants;
using FluentValidation;

namespace Application.Features.Customers.Commands.CreateCustomerReceipt;

public class CreateCustomerReceiptValidator : AbstractValidator<CreateCustomerReceiptCommand>
{
    public CreateCustomerReceiptValidator()
    {
        CascadeMode = CascadeMode.StopOnFirstFailure;

        RuleFor(x => x.IdempotencyKey)
            .NotEmpty().WithMessage("مفتاح العملية مطلوب لمنع التكرار.");

        RuleFor(x => x.PeriodId)
            .GreaterThan(0).WithMessage("رقم الوردية غير صالح.");

        RuleFor(x => x.CustomerId)
            .GreaterThan(0).WithMessage("رقم العميل غير صالح.");

        RuleFor(x => x.Notes).MaximumLength(1000).When(x => !string.IsNullOrEmpty(x.Notes));

        RuleFor(x => x.Payments)
            .NotEmpty().WithMessage("يجب إدخال دفعة مالية واحدة على الأقل في السند.");

        RuleForEach(x => x.Payments).SetValidator(new ReceiptPaymentCommandValidator());


        RuleFor(x => x.Payments)
            .Must(payments =>
            {
                var refs = payments
                     .Where(p => !string.IsNullOrWhiteSpace(p.ReferenceNumber))
                     .Select(p => (
                      p.MethodId,
                      AccountId: p.MethodId == PaymentMethodConsts.Cash ? SystemAccountConsts.MainCashAccountId : p.AccountId,
                      Ref: p.ReferenceNumber!.Trim().ToUpperInvariant()
                      ))
                       .ToList();
                return refs.Count == refs.Distinct().Count();
            })
                .WithMessage("لا يمكن تكرار نفس رقم المرجع مع نفس طريقة الدفع ونفس الحساب المالي في السند الواحد.");

        RuleForEach(x => x.SpecificInvoiceIdsToPay)
           .GreaterThan(0).WithMessage("جميع أرقام الفواتير المحددة للسداد يجب أن تكون أرقاماً موجبة أكبر من الصفر.")
           .When(x => x.SpecificInvoiceIdsToPay != null && x.SpecificInvoiceIdsToPay.Any());
    }


}

public class ReceiptPaymentCommandValidator : AbstractValidator<ReceiptPaymentCommand>
{
    public ReceiptPaymentCommandValidator()
    {
        RuleFor(x => x.MethodId).GreaterThan(0).WithMessage("طريقة الدفع غير صالحة.");
        RuleFor(x => x.AccountId).GreaterThan(0).WithMessage("حساب الخزينة غير صالح.");
        RuleFor(x => x.CurrencyId).GreaterThan(0).WithMessage("العملة غير صالحة.");
        RuleFor(x => x.Amount).GreaterThan(0).WithMessage("يجب أن يكون المبلغ المدفوع أكبر من صفر.");
        // ✅ 1. إذا كانت طريقة الدفع ليست كاش، فالمرجع إجباري
        RuleFor(x => x.ReferenceNumber)
            .NotEmpty().WithMessage("رقم المرجع إجباري لجميع طرق الدفع غير النقدية (بنك / بطاقة).")
            .When(x => x.MethodId != PaymentMethodConsts.Cash);

        // ✅ 2. إذا تم إرسال رقم مرجع (ليس null وليس فارغاً)، يجب ألا يتجاوز 100 حرف
        RuleFor(x => x.ReferenceNumber)
            .MaximumLength(100).WithMessage("رقم المرجع لا يمكن أن يتجاوز 100 حرف.")
            .When(x => !string.IsNullOrWhiteSpace(x.ReferenceNumber));
    }
}
