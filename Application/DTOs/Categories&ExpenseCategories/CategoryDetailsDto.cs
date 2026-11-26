namespace Application.DTOs.Categories;
public record CategoryDetailsDto(
    int CategoryId,
    string Name,
    int? ParentCategoryId,
    bool IsActive,
    DateTime? CreatedAt,
    int CreatedBy,
    DateTime? LastModified,
    int UserModified,
    int? DeactivatedByUserId,
    DateTime? DeactivatedDate
);