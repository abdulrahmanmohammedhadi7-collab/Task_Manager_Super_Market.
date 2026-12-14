using FluentValidation;

namespace Application.Features.CashTransactions.Commands.ExchangeCash;

public class ExchangeCashValidator : AbstractValidator<ExchangeCashCommand>
{
    public ExchangeCashValidator()
    {
        CascadeMode = CascadeMode.StopOnFirstFailure;

        RuleFor(x => x.FromAccountId).GreaterThan(0).WithMessage("الحساب المرسِل غير صالح.");
        RuleFor(x => x.ToAccountId)
            .GreaterThan(0).WithMessage("الحساب المستلِم غير صالح.")
            .NotEqual(x => x.FromAccountId).WithMessage("لا يمكن إجراء المصارفة من حساب إلى نفس الحساب.");

        RuleFor(x => x.MethodId).GreaterThan(0).WithMessage("طريقة الدفع غير صالحة.");
        RuleFor(x => x.FromCurrencyId).GreaterThan(0).WithMessage("العملة المرسَلة غير صالحة.");
        RuleFor(x => x.ToCurrencyId)
            .GreaterThan(0).WithMessage("العملة المستلَمة غير صالحة.")
            .NotEqual(x => x.FromCurrencyId).WithMessage("المصارفة تتطلب عملتين مختلفتين؛ للتحويل بنفس العملة استخدم مسار التحويل العادي.");

        RuleFor(x => x.FromAmount).GreaterThan(0m).WithMessage("المبلغ المرسَل يجب أن يكون أكبر من الصفر.");
        RuleFor(x => x.ToAmount).GreaterThan(0m).WithMessage("المبلغ المستلَم يجب أن يكون أكبر من الصفر.");

        RuleFor(x => x.PeriodId)
            .GreaterThan(0).WithMessage("رقم الوردية غير صالح.")
            .When(x => x.PeriodId.HasValue);

        RuleFor(x => x.ReferenceNumber)
            .MaximumLength(100).WithMessage("رقم المرجع يجب ألا يتجاوز 100 حرف.")
            .When(x => !string.IsNullOrEmpty(x.ReferenceNumber));

        RuleFor(x => x.Notes)
            .MaximumLength(1000).WithMessage("الملاحظات يجب ألا تتجاوز 1000 حرف.")
            .When(x => !string.IsNullOrEmpty(x.Notes));
    }
}