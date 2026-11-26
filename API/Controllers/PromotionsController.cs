using API.Requests.Promotions;
using Application.Features.Promotions.Commands.CreatePromotion;
using Application.Features.Promotions.Commands.DeactivatePromotion;
using Application.Features.Promotions.Commands.ReactivatePromotion;
using Application.Features.Promotions.Commands.UpdatePromotion;
using Application.Features.Promotions.PormotionItems.Command.AddPromotionItems;
using Application.Features.Promotions.PormotionItems.Command.DeactivatePromotionItem;
using Application.Features.Promotions.PormotionItems.Command.ReactivatePromotionItem;
using Application.Features.Promotions.PormotionItems.Queries.GetPromotionItemsByPromoId;
using Application.Features.Promotions.PromotionRules.Commands.CreatePromotionRule;
using Application.Features.Promotions.PromotionRules.Commands.DeactivatePromotionRule;
using Application.Features.Promotions.PromotionRules.Commands.ReactivatePromotionRule;
using Application.Features.Promotions.PromotionRules.Commands.UpdatePromotionRule;
using Application.Features.Promotions.PromotionRules.Queries.GetPromotionRulesByPromoId;
using Application.Features.Promotions.Queries.GetPromotionDetailsById;
using Application.Features.Promotions.Queries.GetPromotionsPaged;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [Route("api/[controller]")]

    public class PromotionsController : BaseApiController
    {
        private readonly IMediator _mediator;
        public PromotionsController(IMediator mediator) => _mediator = mediator;

        // ==========================================
        // 1️⃣ عمليات واستعلامات رأس العرض (Promotions)
        // ==========================================

        [HttpGet]
        [Authorize(Policy = "VIEW_ALL_PROMOTIONS")]
        public async Task<IActionResult> GetPromotionsPaged(
            [FromQuery] GetPromotionsPagedQuery query,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(query, cancellationToken);
            return HandleResult(result);
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "GET_PROMOTION_BY_ID")]
        public async Task<IActionResult> GetPromotionById(
            int id,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetPromotionDetailsByIdQuery(id), cancellationToken);
            return HandleResult(result);
        }

        [HttpPost]
        [Authorize(Policy = "CREATE_PROMOTION")]
        public async Task<IActionResult> CreatePromotion([FromBody] CreatePromotionRequest request,CancellationToken cancellationToken)
        {
            var rulesDto = request.Rules
                .Select(r => new CreatePromotionRulesCommand(r.ThresholdValue, r.RewardValue))
                .ToList();

            var command = new CreatePromotionCommand(
                PromoName: request.PromoName,
                PromoTypeId: request.PromoTypeId,
                TargetId: request.TargetId,
                StartDate: request.StartDate,
                EndDate: request.EndDate,
                Priority: request.Priority,
                Rules: rulesDto,
                TargetItemIds: request.TargetItemIds
            );

            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{id:int}")]
        [Authorize(Policy = "UPDATE_PROMOTION")]
        public async Task<IActionResult> UpdatePromotion(
            int id,
            [FromBody] UpdatePromotionRequest request,
            CancellationToken cancellationToken)
        {
            var command = new UpdatePromotionCommand(
                PromoId: id,
                PromoName: request.PromoName,
                StartDate: request.StartDate,
                EndDate: request.EndDate,
                Priority: request.Priority
            );

            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{id:int}/deactivate")]
        [Authorize(Policy = "DEACTIVATE_PROMOTION")]
        public async Task<IActionResult> DeactivatePromotion(
            int id,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new DeactivatePromotionCommand(id), cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{id:int}/reactivate")]
        [Authorize(Policy = "REACTIVATE_PROMOTION")]
        public async Task<IActionResult> ReactivatePromotion(
            int id,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new ReactivatePromotionCommand(id), cancellationToken);
            return HandleResult(result);
        }

        // ==========================================
        // 2️⃣ عمليات واستعلام قواعد العرض (Nested: Rules)
        // ==========================================

        [HttpGet("{promoId:int}/rules")]
        [Authorize(Policy = "GET_PROMOTION_BY_ID")]
        public async Task<IActionResult> GetPromotionRules(
            int promoId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetPromotionRulesByPromoIdQuery(promoId), cancellationToken);
            return HandleResult(result);
        }

        [HttpPost("{promoId:int}/rules")]
        [Authorize(Policy = "UPDATE_PROMOTION")]
        public async Task<IActionResult> AddPromotionRule(int promoId,[FromBody] PromotionRuleRequest request,
            CancellationToken cancellationToken)
        {
            var command = new CreatePromotionRuleCommand(promoId, request.ThresholdValue, request.RewardValue);
            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{promoId:int}/rules/{ruleId:int}")]
        [Authorize(Policy = "UPDATE_PROMOTION")]
        public async Task<IActionResult> UpdatePromotionRule(
            int promoId,
            int ruleId,
            [FromBody] PromotionRuleRequest request,
            CancellationToken cancellationToken)
        {
            var command = new UpdatePromotionRuleCommand(ruleId, request.ThresholdValue, request.RewardValue);
            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{promoId:int}/rules/{ruleId:int}/deactivate")]
        [Authorize(Policy = "UPDATE_PROMOTION")]
        public async Task<IActionResult> DeactivatePromotionRule(
            int promoId,
            int ruleId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new DeactivatePromotionRuleCommand(ruleId), cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{promoId:int}/rules/{ruleId:int}/reactivate")]
        [Authorize(Policy = "UPDATE_PROMOTION")]
        public async Task<IActionResult> ReactivatePromotionRule(
            int promoId,
            int ruleId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new ReactivatePromotionRuleCommand(ruleId), cancellationToken);
            return HandleResult(result);
        }

        // ==========================================
        // 3️⃣ عمليات واستعلام عناصر العرض (Nested: Items)
        // ==========================================

        [HttpGet("{promoId:int}/items")]
        [Authorize(Policy = "GET_PROMOTION_BY_ID")]
        public async Task<IActionResult> GetPromotionItems(
            int promoId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetPromotionItemsByPromoIdQuery(promoId), cancellationToken);
            return HandleResult(result);
        }

        [HttpPost("{promoId:int}/items")]
        [Authorize(Policy = "UPDATE_PROMOTION")]
        public async Task<IActionResult> AddPromotionItems(
            int promoId,
            [FromBody] AddPromotionItemsRequest request,
            CancellationToken cancellationToken)
        {
            var command = new AddPromotionItemsCommand(promoId, request.TargetItemIds);
            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{promoId:int}/items/{promoItemId:int}/deactivate")]
        [Authorize(Policy = "UPDATE_PROMOTION")]
        public async Task<IActionResult> DeactivatePromotionItem(
            int promoId,
            int promoItemId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new DeactivatePromotionItemCommand(promoItemId), cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{promoId:int}/items/{promoItemId:int}/reactivate")]
        [Authorize(Policy = "UPDATE_PROMOTION")]
        public async Task<IActionResult> ReactivatePromotionItem(
            int promoId,
            int promoItemId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new ReactivatePromotionItemCommand(promoItemId), cancellationToken);
            return HandleResult(result);
        }
    }

 
}
