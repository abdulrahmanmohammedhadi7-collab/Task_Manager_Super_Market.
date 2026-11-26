namespace Application.DTOs.Categories
{
    public record CategorySummaryDto(
    int CategoryId,
    string Name,
    int? ParentCategoryId
);
}
