

namespace Application.DTOs.Promotions
{
    public record PromotionListItemDto(
        int PromoId,
        string PromoName,
        int PromoTypeId,
        string PromoTypeName,
        int TargetId,
        string TargetName,
        DateTime StartDate,
        DateTime EndDate,
        int Priority,
        bool IsActive,
        string TimeStatus, // "ACTIVE_NOW" | "UPCOMING" | "EXPIRED" | "INACTIVE"
        int ActiveRulesCount,
        int ActiveItemsCount
    );
}
