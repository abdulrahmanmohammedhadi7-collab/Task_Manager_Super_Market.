using System;
using System.Collections.Generic;
using System.Linq;

namespace Application.Interfaces.Models
{
    // 1. قواعد العرض
    public record CachedPromoRuleDto(decimal ThresholdValue, decimal RewardValue);

    // 2. رأس العرض (أضفنا تواريخ البداية والنهاية لكي نفحصها لاحقاً وقت الفاتورة)
    public record CachedPromotionDto(
        int PromoId,
        int Priority,
        string PromoTypeName,
        DateTime StartDate,
        DateTime EndDate,
        List<CachedPromoRuleDto> Rules
    );

    // 3. هذا الكائن هو "المحفظة" التي سنخزنها في الـ RAM وتحتوي على القواميس الجاهزة
    public record PromoLookupsData(
        ILookup<int, CachedPromotionDto> ProductPromos,
        ILookup<int, CachedPromotionDto> CategoryPromos
    );
}
