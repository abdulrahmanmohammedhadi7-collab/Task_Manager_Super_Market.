

namespace Application.DTOs.Inventory
{
    public record InventoryLogItemDto(
        int LogId,
        DateTime LogDate,
        int LocationId,
        string LocationName,
        int ProductId,
        string ProductName,
        int UnitId,
        string UnitName,
        decimal ChangeQuantity,
        decimal BalanceAfterChange,
        int ReasonTypeId,
        string ReasonCode,
        string? ReasonDescription,
        string SourceType,          // ORDER | ORDER_RETURN | PURCHASE | PURCHASE_RETURN | TRANSFER | ADJUSTMENT
        int? SourceId,
        string? SourceReference,    // INV-... | RET-... | PUR-... | PRET-... | TRF-...
        string? Notes,
        string CreatedByUsername
    );
}
