using Application.Common.Models;
using MediatR;

namespace Application.Features.Promotions.PormotionItems.Command.ReactivatePromotionItem
{
    public sealed record ReactivatePromotionItemCommand(int PromoItemId) : IRequest<Result<bool>>;
}
