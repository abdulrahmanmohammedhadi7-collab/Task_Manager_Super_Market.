using Application.Common.Models;
using Application.DTOs.Categories_ExpeseCategories;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;

namespace Application.Features.ExpenseCategories.Queries.GetExpenseCategories
{
    public class GetExpenseCategoriesQueryHandler: IRequestHandler<GetExpenseCategoriesQuery, Result<IReadOnlyList<ExpenseCategoryDto>>>
    {
        private readonly IGenericRepository<ExpenseCategory> _repo;
        public GetExpenseCategoriesQueryHandler(IGenericRepository<ExpenseCategory> repo) => _repo = repo;

        public async Task<Result<IReadOnlyList<ExpenseCategoryDto>>> Handle(
            GetExpenseCategoriesQuery request, CancellationToken cancellationToken)
        {
            var list = await _repo.GetAllAsync(
                selector: c => new ExpenseCategoryDto(
                    c.ExpenseCategoryId,
                    c.Name,
                    c.ParentCategoryId,
                    c.ParentCategory != null ? c.ParentCategory.Name : null,
                    c.IsTaxDeductible,
                    c.IsActive
                ),
                predicate: request.IsActive.HasValue ? c => c.IsActive == request.IsActive.Value : null,
                orderBy: q => q.OrderBy(c => c.ParentCategoryId).ThenBy(c => c.Name));

            return Result<IReadOnlyList<ExpenseCategoryDto>>.Success(list, 200, "تم جلب فئات المصروفات بنجاح.");
        }
    }
}
