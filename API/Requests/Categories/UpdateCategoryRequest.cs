namespace API.Requests.Categories
{
    public record UpdateCategoryRequest(
       string Name,
       int? ParentCategoryId
   );
}