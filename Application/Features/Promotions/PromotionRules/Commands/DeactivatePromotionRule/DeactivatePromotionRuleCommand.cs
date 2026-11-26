using Application.Common.Models;
using MediatR;


namespace Application.Features.Promotions.PromotionRules.Commands.DeactivatePromotionRule
{
    public sealed record DeactivatePromotionRuleCommand(int RuleId) : IRequest<Result<bool>>;

}
