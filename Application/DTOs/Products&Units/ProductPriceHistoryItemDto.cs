

namespace Application.DTOs.Products_Units
{
    public record ProductPriceHistoryItemDto(
        int HistoryId,
        int UnitId,
        decimal EffectivePrice,
        decimal EffectiveCost,
        DateTime ChangeDate,
        DateTime? EndDate,
        bool IsCurrent,
        string CreatedByUsername
    );
}
