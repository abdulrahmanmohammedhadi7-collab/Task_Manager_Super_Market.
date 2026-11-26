using Domain.Constants;
using FluentValidation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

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
            RuleFor(x => x.ExchangeRate).GreaterThan(0m).When(x => x.ExchangeRate.HasValue);
            RuleFor(x => x)
                .Must(x => !x.ExchangeRate.HasValue || x.ExchangeRate.Value == 1m)
                .WithMessage("سعر الصرف لليمني يجب أن يكون 1.")
                .When(x => x.CurrencyId == CurrencyConsts.YER);
        }
    }
}
