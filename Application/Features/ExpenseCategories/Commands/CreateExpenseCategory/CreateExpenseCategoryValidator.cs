using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;


namespace Application.Features.ExpenseCategories.Commands.CreateExpenseCategory
{
    public class CreateExpenseCategoryValidator : AbstractValidator<CreateExpenseCategoryCommand>
    {
        private readonly IGenericRepository<ExpenseCategory> _repo;

        public CreateExpenseCategoryValidator(IGenericRepository<ExpenseCategory> repo)
        {
            _repo = repo;

            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.ParentCategoryId)
                .GreaterThan(0).WithMessage("رقم الفئة الأب غير صالح.")
                .When(x => x.ParentCategoryId.HasValue);

            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("اسم فئة المصروف مطلوب.")
                .Must(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length >= 3)
                .WithMessage("اسم فئة المصروف يجب أن يحتوي على 3 أحرف حقيقية على الأقل.")
                .Must(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length <= 100)
                .WithMessage("اسم فئة المصروف يجب ألا يتجاوز 100 حرف.")
                .Must(n => n != null && !n.Contains("  "))
                .WithMessage("اسم فئة المصروف لا يجب أن يحتوي على مسافات مزدوجة.");

            // حماية فهرسي UQ_ExpenseCategoryName_Root و UQ_ExpenseCategoryName_Child
            RuleFor(x => x)
                .MustAsync(async (cmd, ct) => !await _repo.AnyAsync(
                    c => c.ParentCategoryId == cmd.ParentCategoryId && c.Name == cmd.Name.Trim()))
                .WithMessage("اسم فئة المصروف مسجل مسبقاً تحت نفس المستوى.")
                .When(x => !string.IsNullOrWhiteSpace(x.Name));
        }
    }
}
