using Application.Common.Models;
using MediatR;

namespace Application.Features.ExpenseCategories.Commands.UpdateExpenseCategory
{
    public sealed record UpdateExpenseCategoryCommand(
        int ExpenseCategoryId,
        string Name,
        int? ParentCategoryId,
        bool IsTaxDeductible
    ) : IRequest<Result<bool>>;
}
