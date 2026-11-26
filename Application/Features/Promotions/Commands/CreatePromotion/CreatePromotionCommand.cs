
using Application.Common.Models;
using MediatR;

namespace Application.Features.Promotions.Commands.CreatePromotion
{
    // 🌟 الـ DTO المساعد لقواعد العرض (شرائح الكمية والمكافأة) 🌟
    public record CreatePromotionRulesCommand(
        decimal ThresholdValue,
        decimal RewardValue
    );

    // 🌟 الـ Command الرئيسي 🌟
    public sealed record CreatePromotionCommand(
        string PromoName,
        int PromoTypeId,
        int TargetId,
        int Priority,
        DateTime StartDate,
        DateTime EndDate,
        IReadOnlyList<CreatePromotionRulesCommand> Rules,
        IReadOnlyList<int> TargetItemIds// أرقام المنتجات (إذا Target = Product) أو أرقام الأقسام (إذا Target = Category)
    ) : IRequest<Result<int>>; // نرجع int وهو رقم العرض (PromoID) بعد إنشائه
}
