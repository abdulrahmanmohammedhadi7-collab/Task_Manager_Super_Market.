using Application.Common.Models;
using MediatR;

namespace Application.Features.ExpenseCategories.Commands.ReactivateExpenseCategory
{
    public sealed record ReactivateExpenseCategoryCommand(int ExpenseCategoryId) : IRequest<Result<bool>>;
}
