namespace API.Requests.Categories_ExpenseCategory
{
    public sealed record UpdateExpenseCategoryRequest(string Name, int? ParentCategoryId, bool IsTaxDeductible);

}
