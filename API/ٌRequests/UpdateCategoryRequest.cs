namespace API.Requests.Categories
{
    public class UpdateCategoryRequest
    {
        public string Name { get; set; } = null!;
        public int? ParentCategoryId { get; set; }

    }
}