

namespace Application.DTOs.Inventory
{
    public record InventoryBalanceItemDto(
        int LocationId,
        string LocationName,
        string LocationType,
        int ProductId,
        string ProductName,
        int CategoryId,
        string CategoryName,
        string? BaseUnitName,
        string? BaseBarcode,
        decimal Quantity,
        decimal MinStockLevel,
        bool IsLowStock,
        DateTime? LastModified
    );
}
