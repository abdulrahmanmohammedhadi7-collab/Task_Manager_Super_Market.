using Application.Common.Models;
using MediatR;

namespace Application.Features.ExpenseCategories.Commands.DeactivateExpenseCategory
{
    public sealed record DeactivateExpenseCategoryCommand(int ExpenseCategoryId) : IRequest<Result<bool>>;
}
