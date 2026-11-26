using Application.Interfaces.Models;


namespace Application.DTOs.Inventory
{
    
    public record InventoryValuationReportDto(
        decimal GrandTotalCostValueYER,  // إجمالي رأس المال بالتكلفة
        decimal GrandTotalSaleValueYER,  // إجمالي القيمة البيعية المتوقعة
        decimal EstimatedTotalProfitYER, // الربح المتوقع من بيع المخزون
        int TotalProductsCount,
        int LowStockProductsCount,
        PagedResult<InventoryValuationItemDto> PagedItems
    );

    public record InventoryValuationItemDto(
        int ProductId,
        string ProductName,
        int CategoryId,
        string CategoryName,
        decimal MinStockLevel,
        decimal TotalBaseQuantity,
        int BaseUnitId,
        string UnitName,
        string Barcode,
        decimal BaseSalePrice,
        int CurrencyId,
        decimal ExchangeRateUsed,
        decimal BaseUnitCostYER,
        decimal TotalCostValueYER,
        decimal TotalSaleValueYER
    );
}
