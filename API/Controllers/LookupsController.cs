using Application.Features.Lookups.Queries.GetAccountTypes;
using Application.Features.Lookups.Queries.GetInventoryReasons;
using Application.Features.Lookups.Queries.GetOrderStatuses;
using Application.Features.Lookups.Queries.GetOrderTypes;
using Application.Features.Lookups.Queries.GetPaymentStatuses;
using Application.Features.Lookups.Queries.GetPromotionTargets;
using Application.Features.Lookups.Queries.GetPromoTypes;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[Route("api/[controller]")]
public class LookupsController : BaseApiController
{
    private readonly IMediator _mediator;

    public LookupsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    // 1️⃣ أنواع الطلبات (بيع، مرتجع...)
    [HttpGet("order-types")]
    public async Task<IActionResult> GetOrderTypes()
    {
        var query = new GetOrderTypesQuery();
        var result = await _mediator.Send(query);
        return HandleResult(result);
    }

    // 2️⃣ حالات الطلبات (معلق، مكتمل...)
    [HttpGet("order-statuses")]
    public async Task<IActionResult> GetOrderStatuses()
    {
        var query = new GetOrderStatusesQuery();
        var result = await _mediator.Send(query);
        return HandleResult(result);
    }

    // 3️⃣ حالات הדفع (مدفوع، آجل...)
    [HttpGet("payment-statuses")]
    public async Task<IActionResult> GetPaymentStatuses()
    {
        var query = new GetPaymentStatusesQuery();
        var result = await _mediator.Send(query);
        return HandleResult(result);
    }

    // 4️⃣ أنواع الحسابات المالية (كاش، بنك...)
    [HttpGet("account-types")]
    public async Task<IActionResult> GetAccountTypes()
    {
        var query = new GetAccountTypeQuery();
        var result = await _mediator.Send(query);
        return HandleResult(result);
    }

    // 4️⃣ أسباب حركات المخزون (تالف، تسوية، مرتجع...)
    [HttpGet("inventory-reasons")]
    public async Task<IActionResult> GetInventoryReasons()
    {
        var query = new GetInventoryReasonsQuery();
        var result = await _mediator.Send(query);

        return HandleResult(result);
    }
    // 6️⃣ أنواع העروض (خصم، باقة...)
    [HttpGet("promo-types")]
    public async Task<IActionResult> GetPromoTypes()
    {
        var query = new GetPromoTypeQuery();
        var result = await _mediator.Send(query);
        return HandleResult(result);
    }

    // 7️⃣ أهداف העروض (الكل، قسم، منتج...)
    [HttpGet("promotion-targets")]
    public async Task<IActionResult> GetPromotionTargets()
    {
        var query = new GetPromotionTargetQuery();
        var result = await _mediator.Send(query);
        return HandleResult(result);
    }
}