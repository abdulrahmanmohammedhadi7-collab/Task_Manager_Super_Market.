namespace Application.DTOs.Orders
{// هذا الريكورد يمثل السطر بعد أن قام محرك العروض بحساب خصوماته
    public record PromotedItemDto(
        int UnitId,
        decimal Quantity,
        bool IsFreeItem,
        decimal ManualDiscount,

        // 🌟 هذه هي الإضافات التي يعطيها محرك العروض
        decimal PromoDiscountBaseYER,
        int? AppliedPromoID
    );
}
