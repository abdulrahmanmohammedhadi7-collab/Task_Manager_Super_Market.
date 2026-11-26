

namespace Application.DTOs.TransferOrders
{
    public record TransferOrderListItemDto(
        int TransferId,
        string TransferNumber,
        DateTime TransferDate,
        int FromLocationId,
        string FromLocationName,
        int ToLocationId,
        string ToLocationName,
        string CreatedByUsername,
        int ItemsCount,
        decimal TotalEstimatedCostYER,
        bool IsActive
    );
}
