namespace Application.DTOs;

public class CategoryTreeDto
{
    public int CategoryId { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public List<CategoryTreeDto> SubCategories { get; set; } = new List<CategoryTreeDto>();
}