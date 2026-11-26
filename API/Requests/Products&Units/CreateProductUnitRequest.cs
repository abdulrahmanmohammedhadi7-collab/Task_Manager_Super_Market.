namespace API.Requests.Products
{

    public sealed record CreateProductUnitRequest(
        string UnitName, string Barcode, decimal PiecesPerUnit,
        int CurrencyId, decimal SalePrice, decimal InitialCostYER = 0m);
}
