namespace API.Requests.Products
{
    public sealed record UpdateProductUnitRequest(
        int ProductId, string UnitName, string Barcode,
        decimal PiecesPerUnit, int CurrencyId, decimal SalePrice);
}
