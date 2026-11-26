using Application.Common.Models;
using MediatR;

namespace Application.Features.Promotions.PormotionItems.Command.AddPromotionItems
{

    public sealed record AddPromotionItemsCommand(
        int PromoId,
        IReadOnlyList<int> TargetItemIds // أرقام المنتجات (لو Target = Product) أو أرقام الأقسام (لو Target = Category)
    ) : IRequest<Result<int>>;
}
