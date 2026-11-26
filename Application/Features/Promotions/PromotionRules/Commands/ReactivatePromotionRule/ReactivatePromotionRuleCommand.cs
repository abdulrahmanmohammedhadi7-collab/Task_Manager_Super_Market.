using Application.Common.Models;
using MediatR;


namespace Application.Features.Promotions.PromotionRules.Commands.ReactivatePromotionRule
{
    public sealed record ReactivatePromotionRuleCommand(int RuleId) : IRequest<Result<bool>>;
}
