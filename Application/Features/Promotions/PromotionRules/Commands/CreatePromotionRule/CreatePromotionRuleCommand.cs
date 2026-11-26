

using Application.Common.Models;
using MediatR;

namespace Application.Features.Promotions.PromotionRules.Commands.CreatePromotionRule
{
    public sealed record CreatePromotionRuleCommand(int PromoId,decimal ThresholdValue, decimal RewardValue) : IRequest<Result<int>>;
}
