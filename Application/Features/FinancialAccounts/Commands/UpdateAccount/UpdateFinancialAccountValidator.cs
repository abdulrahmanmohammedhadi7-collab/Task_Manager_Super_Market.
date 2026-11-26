using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;


namespace Application.Features.FinancialAccounts.Commands.UpdateAccount
{
    public class UpdateFinancialAccountValidator : AbstractValidator<UpdateFinancialAccountCommand>
    {
        public UpdateFinancialAccountValidator(IGenericRepository<FinancialAccount> repo)
        {

            CascadeMode = CascadeMode.StopOnFirstFailure;


            RuleFor(x => x.AccountId).GreaterThan(0).WithMessage("رقم الحساب المالي غير صالح.");
            RuleFor(x => x.AccountTypeId).GreaterThan(0).WithMessage("نوع الحساب المالي غير صالح.");
            RuleFor(x => x.BaseCurrencyId).GreaterThan(0).WithMessage("العملة غير صالحة.");

            RuleFor(x => x.AccountName)
                .NotEmpty().WithMessage("اسم الحساب المالي مطلوب.")
                .Must(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length >= 3 && n.Trim().Length <= 100 && !n.Contains("  "))
                .WithMessage("اسم الحساب يجب أن يكون بين 3 و 100 حرف بدون مسافات مزدوجة.");

            RuleFor(x => x)
                .MustAsync(async (cmd, ct) => !await repo.AnyAsync(
                    a => a.AccountId != cmd.AccountId && a.AccountName == cmd.AccountName.Trim()))
                .WithMessage("اسم الحساب المالي مسجل لحساب آخر مسبقاً.")
                .When(x => x.AccountId > 0 && !string.IsNullOrWhiteSpace(x.AccountName));
        }
    }
}
