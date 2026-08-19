
namespace Application.DTOs
{
    public class CategorySummaryDto
    {
        public int CategoryId { get; set; }

        public string Name { get; set; } = null!;

        public int? ParentCategoryId { get; set; }
    }
}
