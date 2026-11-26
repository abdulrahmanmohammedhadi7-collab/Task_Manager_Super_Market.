
namespace Application.DTOs.Categories_ExpeseCategories
{
    public record ExpenseCategoryDto(
        int ExpenseCategoryId,
        string Name,
        int? ParentCategoryId,
        string? ParentCategoryName,
        bool IsTaxDeductible,
        bool IsActive
    );
}
