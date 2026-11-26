using Application.Common.Models;
using MediatR;


namespace Application.Features.ExpenseCategories.Commands.CreateExpenseCategory
{
    public sealed record CreateExpenseCategoryCommand(
        string Name,
        int? ParentCategoryId = null,
        bool IsTaxDeductible = true
    ) : IRequest<Result<int>>;
}
