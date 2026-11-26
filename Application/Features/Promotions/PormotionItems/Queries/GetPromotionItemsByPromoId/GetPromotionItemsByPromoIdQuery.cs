

using Application.Common.Models;
using Application.DTOs.Promotions;
using MediatR;

namespace Application.Features.Promotions.PormotionItems.Queries.GetPromotionItemsByPromoId
{
    public sealed record GetPromotionItemsByPromoIdQuery(int PromoId): IRequest<Result<IReadOnlyList<PromotionItemDto>>>;
}
