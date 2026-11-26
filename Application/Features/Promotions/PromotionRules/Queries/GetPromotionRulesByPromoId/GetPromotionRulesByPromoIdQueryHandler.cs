

using Application.Common.Models;
using Application.DTOs.Promotions;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;

namespace Application.Features.Promotions.PromotionRules.Queries.GetPromotionRulesByPromoId
{
    public class GetPromotionRulesByPromoIdQueryHandler: IRequestHandler<GetPromotionRulesByPromoIdQuery, Result<IReadOnlyList<PromotionRuleDto>>>
    {
        private readonly IGenericRepository<PromotionRule> _ruleRepo;

        public GetPromotionRulesByPromoIdQueryHandler(IGenericRepository<PromotionRule> ruleRepo)
        {
            _ruleRepo = ruleRepo;
        }

        public async Task<Result<IReadOnlyList<PromotionRuleDto>>> Handle(GetPromotionRulesByPromoIdQuery request,CancellationToken cancellationToken)
        {
            if (request.PromoId <= 0)
                return Result<IReadOnlyList<PromotionRuleDto>>.Failure("رقم العرض غير صالح.", 400);

            var rules = await _ruleRepo.GetAllAsync(
                selector: r => new PromotionRuleDto(
                    r.RuleId,
                    r.PromoId,
                    r.ThresholdValue,
                    r.RewardValue,
                    r.IsActive
                ),
                predicate: r => r.PromoId == request.PromoId,
                orderBy: q => q.OrderByDescending(r => r.IsActive).ThenBy(r => r.ThresholdValue));

            return Result<IReadOnlyList<PromotionRuleDto>>.Success(rules, 200, "تم جلب قواعد العرض بنجاح.");
        }
    }
}
