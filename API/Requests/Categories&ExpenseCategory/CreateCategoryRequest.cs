namespace API.Requests.Categories;
public record CreateCategoryRequest(
    string Name,
    int? ParentCategoryId
);