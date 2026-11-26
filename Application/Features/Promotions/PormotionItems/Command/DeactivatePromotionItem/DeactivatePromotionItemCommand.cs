using Application.Common.Models;
using MediatR;

namespace Application.Features.Promotions.PormotionItems.Command.DeactivatePromotionItem
{
    public sealed record DeactivatePromotionItemCommand(int PromoItemId) : IRequest<Result<bool>>;
}
