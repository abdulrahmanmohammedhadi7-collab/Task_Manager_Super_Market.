namespace API.Requests.Products
{
    public record LoadAndSearchProducts(
        string? SearchTerm,
        int? CategoryId,
        int? SupplierId,
        bool? IsActive,
        int PageNumber = 1,
        int PageSize = 20
    );
}
