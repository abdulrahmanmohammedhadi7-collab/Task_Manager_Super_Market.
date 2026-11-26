namespace Application.DTOs.Categories;

public record CategoryTreeDto(
    int CategoryId,
    string Name,
    bool IsActive,
    List<CategoryTreeDto> SubCategories
);