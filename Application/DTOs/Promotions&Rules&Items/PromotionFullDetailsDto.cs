

namespace Application.DTOs.Promotions
{
    public record PromotionFullDetailsDto(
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
        string TimeStatus,
        int OrdersUsageCount,          // عدد مرات تطبيق العرض في المبيعات
        decimal TotalDiscountGivenYER, // إجمالي الخصومات الممنوحة بهذا العرض باليمني
        DateTime? CreatedAt,
        int CreatedBy,
        DateTime? LastModified,
        int UserModified,
        int? DeactivatedByUserId,
        DateTime? DeactivatedDate,
        IReadOnlyList<PromotionRuleDto> Rules,
        IReadOnlyList<PromotionItemDto> Items
    );

    public record PromotionItemDto(
    int PromoItemId,
    int PromoId,
    int? ProductId,
    string? ProductName,
    int? CategoryId,
    string? CategoryName,
    bool IsActive
);
    public record PromotionRuleDto(
    int RuleId,
    int PromoId,
    decimal ThresholdValue,
    decimal RewardValue,
    bool IsActive
);
}
