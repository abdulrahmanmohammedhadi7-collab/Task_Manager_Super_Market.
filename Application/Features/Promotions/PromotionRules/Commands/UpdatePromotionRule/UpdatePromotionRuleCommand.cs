

using Application.Common.Models;
using MediatR;

namespace Application.Features.Promotions.PromotionRules.Commands.UpdatePromotionRule
{
    public sealed record UpdatePromotionRuleCommand(int RuleId, decimal ThresholdValue,decimal RewardValue) : IRequest<Result<bool>>;
}
