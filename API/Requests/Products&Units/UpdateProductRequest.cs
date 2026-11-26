namespace API.Requests.Products
{
    public sealed record UpdateProductRequest(
             string Name, int CategoryId, int? SupplierId, int TaxClassId,
             decimal MinStockLevel, string? ImagePath, bool IsReturnable, bool IsQuickItem);
}
