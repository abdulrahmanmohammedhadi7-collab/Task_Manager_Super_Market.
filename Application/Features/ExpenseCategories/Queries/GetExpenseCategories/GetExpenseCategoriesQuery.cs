using Application.Common.Models;
using Application.DTOs.Categories_ExpeseCategories;
using MediatR;


namespace Application.Features.ExpenseCategories.Queries.GetExpenseCategories
{
    public sealed record GetExpenseCategoriesQuery(bool? IsActive = null)
        : IRequest<Result<IReadOnlyList<ExpenseCategoryDto>>>;
}
