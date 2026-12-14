using Domain.Constants;
using FluentValidation;

namespace Application.Features.CashTransactions.Commands.TransferCash
{
    public class TransferCashValidator : AbstractValidator<TransferCashCommand>
    {
        public TransferCashValidator()
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.FromAccountId).GreaterThan(0).WithMessage("الحساب المرسِل غير صالح.");
            RuleFor(x => x.ToAccountId)
                .GreaterThan(0).WithMessage("الحساب المستلِم غير صالح.")
                .NotEqual(x => x.FromAccountId).WithMessage("لا يمكن التحويل من حساب إلى نفس الحساب.");
            RuleFor(x => x.MethodId).GreaterThan(0).WithMessage("طريقة التحويل غير صالحة.");
            RuleFor(x => x.CurrencyId).GreaterThan(0).WithMessage("العملة غير صالحة.");
            RuleFor(x => x.OriginalAmount).GreaterThan(0m).WithMessage("مبلغ التحويل يجب أن يكون أكبر من الصفر.");

            RuleFor(x => x.PeriodId)
                .GreaterThan(0).WithMessage("رقم الوردية غير صالح.")
                .When(x => x.PeriodId.HasValue);

            RuleFor(x => x.ExchangeRate)
                .GreaterThan(0m).WithMessage("سعر الصرف يجب أن يكون أكبر من الصفر.")
                .When(x => x.ExchangeRate.HasValue);

            RuleFor(x => x)
                .Must(x => !x.ExchangeRate.HasValue || x.ExchangeRate.Value == 1m)
                .WithMessage("سعر الصرف لليمني يجب أن يكون 1.")
                .When(x => x.CurrencyId == CurrencyConsts.YER);

            RuleFor(x => x.ReferenceNumber)
                .MaximumLength(100).WithMessage("رقم المرجع يجب ألا يتجاوز 100 حرف.")
                .When(x => !string.IsNullOrEmpty(x.ReferenceNumber));

            RuleFor(x => x.Notes)
                .MaximumLength(1000).WithMessage("الملاحظات يجب ألا تتجاوز 1000 حرف.")
                .When(x => !string.IsNullOrEmpty(x.Notes));
        }
    }
}