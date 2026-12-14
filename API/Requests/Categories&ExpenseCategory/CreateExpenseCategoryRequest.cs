namespace API.Requests.Categories_ExpenseCategory
{
    public sealed record CreateExpenseCategoryRequest(string Name, int? ParentCategoryId = null, bool IsTaxDeductible = true);

}
