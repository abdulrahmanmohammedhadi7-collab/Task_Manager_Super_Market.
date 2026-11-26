using Application.Common.Models;
using Application.DTOs.Promotions;
using MediatR;


namespace Application.Features.Promotions.PromotionRules.Queries.GetPromotionRulesByPromoId
{

    public sealed record GetPromotionRulesByPromoIdQuery(int PromoId): IRequest<Result<IReadOnlyList<PromotionRuleDto>>>;
}
