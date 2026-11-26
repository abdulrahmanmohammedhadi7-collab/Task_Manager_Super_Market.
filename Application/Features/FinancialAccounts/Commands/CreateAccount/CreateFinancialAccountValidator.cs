using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;


namespace Application.Features.FinancialAccounts.Commands.CreateAccount
{
    public class CreateFinancialAccountValidator : AbstractValidator<CreateFinancialAccountCommand>
    {
        public CreateFinancialAccountValidator(IGenericRepository<FinancialAccount> repo)
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;


            RuleFor(x => x.AccountTypeId).GreaterThan(0).WithMessage("نوع الحساب المالي غير صالح.");
            RuleFor(x => x.BaseCurrencyId).GreaterThan(0).WithMessage("العملة الأساسية للحساب غير صالحة.");

            RuleFor(x => x.AccountName)
                .NotEmpty().WithMessage("اسم الحساب المالي مطلوب.")
                .Must(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length >= 3 && n.Trim().Length <= 100 && !n.Contains("  "))
                .WithMessage("اسم الحساب يجب أن يكون بين 3 و 100 حرف بدون مسافات مزدوجة.")
                .MustAsync(async (name, ct) => !await repo.AnyAsync(a => a.AccountName == name.Trim()))
                .WithMessage("اسم الحساب المالي مسجل مسبقاً.");
        }
    }
}
