using Application.Interfaces.Persistence;
using Domain.Constants;
using Domain.Entities;
using FluentValidation;

namespace Application.Features.CashTransactions.Commands.CreateExpense
{
    public class CreateExpenseValidator : AbstractValidator<CreateExpenseCommand>
    {
        public CreateExpenseValidator(IGenericRepository<CashTransaction> cashRepo)
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.ExpenseCategoryId).GreaterThan(0).WithMessage("يجب اختيار فئة مصروف صالحة.");
            RuleFor(x => x.AccountId).GreaterThan(0).WithMessage("يجب اختيار حساب مالي صالح.");
            RuleFor(x => x.MethodId).GreaterThan(0).WithMessage("يجب اختيار طريقة دفع صالحة.");
            RuleFor(x => x.CurrencyId).GreaterThan(0).WithMessage("يجب اختيار عملة صالحة.");
            RuleFor(x => x.OriginalAmount).GreaterThan(0m).WithMessage("مبلغ المصروف يجب أن يكون أكبر من الصفر.");

            // ✅ إصلاح: منع تمرير PeriodId <= 0 وحماية طول Notes
            RuleFor(x => x.PeriodId)
                .GreaterThan(0).WithMessage("رقم الوردية غير صالح.")
                .When(x => x.PeriodId.HasValue);

            RuleFor(x => x.Notes)
                .MaximumLength(1000).WithMessage("الملاحظات يجب ألا تتجاوز 1000 حرف.")
                .When(x => !string.IsNullOrEmpty(x.Notes));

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

            RuleFor(x => x)
                .MustAsync(async (cmd, ct) => !await cashRepo.AnyAsync(
                    c => c.MethodId == cmd.MethodId
                      && c.AccountId == cmd.AccountId
                      && c.ReferenceNumber == cmd.ReferenceNumber!.Trim()
                      && c.IsActive))
                .WithMessage("رقم المرجع المالي مستخدم مسبقاً على نفس الحساب وطريقة الدفع.")
                .When(x => x.MethodId > 0 && x.AccountId > 0 && !string.IsNullOrWhiteSpace(x.ReferenceNumber));
        }
    }
}