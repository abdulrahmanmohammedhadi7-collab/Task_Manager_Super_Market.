using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.ExpenseCategories.Commands.UpdateExpenseCategory
{
    public class UpdateExpenseCategoryValidator : AbstractValidator<UpdateExpenseCategoryCommand>
    {
        private readonly IGenericRepository<ExpenseCategory> _repo;

        public UpdateExpenseCategoryValidator(IGenericRepository<ExpenseCategory> repo)
        {
            _repo = repo;

            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.ExpenseCategoryId)
                .GreaterThan(0).WithMessage("رقم فئة المصروف غير صالح.");

            RuleFor(x => x.ParentCategoryId)
                .GreaterThan(0).WithMessage("رقم الفئة الأب غير صالح.")
                .NotEqual(x => x.ExpenseCategoryId).WithMessage("لا يمكن جعل فئة المصروف أباً لنفسها.")
                .When(x => x.ParentCategoryId.HasValue);

            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("اسم فئة المصروف مطلوب.")
                .Must(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length >= 3)
                .WithMessage("اسم فئة المصروف يجب أن يحتوي على 3 أحرف حقيقية على الأقل.")
                .Must(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length <= 100)
                .WithMessage("اسم فئة المصروف يجب ألا يتجاوز 100 حرف.")
                .Must(n => n != null && !n.Contains("  "))
                .WithMessage("اسم فئة المصروف لا يجب أن يحتوي على مسافات مزدوجة.");

            RuleFor(x => x)
                .MustAsync(async (cmd, ct) => !await _repo.AnyAsync(
                    c => c.ExpenseCategoryId != cmd.ExpenseCategoryId
                      && c.ParentCategoryId == cmd.ParentCategoryId
                      && c.Name == cmd.Name.Trim()))
                .WithMessage("اسم فئة المصروف مسجل لفئة أخرى تحت نفس المستوى.")
                .When(x => x.ExpenseCategoryId > 0 && !string.IsNullOrWhiteSpace(x.Name));
        }
    }
}
