using Application.Interfaces;
using Domain.Entities;
using FluentValidation;


namespace Application.Features.FinancialAccounts.Commands.UpdateAccount
{
    public class UpdateAccountValidator : AbstractValidator<UpdateAccountCommand>
    {
        public UpdateAccountValidator(IGenericRepository<FinancialAccount> repo)
        {

            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.AccountTypeId)
               .GreaterThan(0).WithMessage("يجب اختيار نوع حساب صالح.");

            RuleFor(x => x.BaseCurrencyId)
                .GreaterThan(0).WithMessage("يجب اختيار نوع عمله صالح.");


            RuleFor(x => x.AccountName)
                .NotEmpty().WithMessage("اسم الحساب مطلوب.")
                .Must(n => n.Trim().Length >= 3).WithMessage("اسم الحساب يجب أن يكون 3 حروف على الأقل.")
                .MaximumLength(100).WithMessage("اسم الحساب يجب الا يتعدى 100 حرف")
                .Must(name => !name.Contains("  ")).WithMessage("اسم الحساب لا يجب أن يحتوي على مسافتين متتاليتين.");


            RuleFor(x => x)
                .MustAsync(async (cmd, ct) => !await repo.AnyAsync(a => a.AccountName == cmd.AccountName.Trim() && a.AccountId != cmd.AccountId))
                .WithName("AccountName")
                .WithMessage(x => $"اسم الحساب '{x.AccountName}' مستخدم مسبقاً.");
        }
    }
}
