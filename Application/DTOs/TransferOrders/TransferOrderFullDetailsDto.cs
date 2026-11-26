

namespace Application.DTOs.TransferOrders
{

    public record TransferOrderFullDetailsDto(
        int TransferId,
        string TransferNumber,
        DateTime TransferDate,
        int FromLocationId,
        string FromLocationName,
        int ToLocationId,
        string ToLocationName,
        int CreatedByUserId,
        string CreatedByUsername,
        string? Notes,
        bool IsActive,
        int? DeactivatedByUserId,
        string? DeactivatedByUsername,
        DateTime? DeactivatedDate,
        decimal TotalEstimatedCostYER,
        IReadOnlyList<TransferDetailItemDto> Items
    );
    public record TransferDetailItemDto(
        int TransferDetailId,
        int UnitId,
        string UnitName,
        string Barcode,
        int ProductId,
        string ProductName,
        decimal Quantity,
        decimal PiecesPerUnitSnapshot,
        decimal TotalBasePieces,      // إجمالي الحبات = Quantity * PiecesPerUnitSnapshot
        decimal UnitCostSnapshot,
        decimal LineTotalCostYER      // تكلفة السطر = Quantity * UnitCostSnapshot
    );
}
