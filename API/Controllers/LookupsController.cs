using Application.Features.Lookups.Queries.GetAccountTypes;
using Application.Features.Lookups.Queries.GetEventTypes;
using Application.Features.Lookups.Queries.GetOrderStatuses;
using Application.Features.Lookups.Queries.GetOrderTypes;
using Application.Features.Lookups.Queries.GetPaymentStatuses;
using Application.Features.Lookups.Queries.GetPromotionTargets;
using Application.Features.Lookups.Queries.GetPromoTypes;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize] 
public class LookupsController : ControllerBase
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
        return Ok(new { Success = true, Data = result, Message = "تم جلب أنواع الطلبات بنجاح." });
    }

    // 2️⃣ حالات الطلبات (معلق، مكتمل...)
    [HttpGet("order-statuses")]
    public async Task<IActionResult> GetOrderStatuses()
    {
        var query = new GetOrderStatusesQuery();
        var result = await _mediator.Send(query);
        return Ok(new { Success = true, Data = result, Message = "تم جلب حالات الطلبات بنجاح." });
    }

    // 3️⃣ حالات הדفع (مدفوع، آجل...)
    [HttpGet("payment-statuses")]
    public async Task<IActionResult> GetPaymentStatuses()
    {
        var query = new GetPaymentStatusesQuery();
        var result = await _mediator.Send(query);
        return Ok(new { Success = true, Data = result, Message = "تم جلب حالات الدفع بنجاح." });
    }

    // 4️⃣ أنواع الحسابات المالية (كاش، بنك...)
    [HttpGet("account-types")]
    public async Task<IActionResult> GetAccountTypes()
    {
        var query = new GetAccountTypeQuery();
        var result = await _mediator.Send(query);
        return Ok(new { Success = true, Data = result, Message = "تم جلب أنواع الحسابات بنجاح." });
    }

    // 5️⃣ أنواع أحداث الوردية (فتح درج، إغلاق...)
    [HttpGet("event-types")]
    public async Task<IActionResult> GetEventTypes()
    {
        var query = new GetEventTypeQuery();
        var result = await _mediator.Send(query);
        return Ok(new { Success = true, Data = result, Message = "تم جلب أنواع الأحداث بنجاح." });
    }

    // 6️⃣ أنواع העروض (خصم، باقة...)
    [HttpGet("promo-types")]
    public async Task<IActionResult> GetPromoTypes()
    {
        var query = new GetPromoTypeQuery();
        var result = await _mediator.Send(query);
        return Ok(new { Success = true, Data = result, Message = "تم جلب أنواع العروض بنجاح." });
    }

    // 7️⃣ أهداف העروض (الكل، قسم، منتج...)
    [HttpGet("promotion-targets")]
    public async Task<IActionResult> GetPromotionTargets()
    {
        var query = new GetPromotionTargetQuery();
        var result = await _mediator.Send(query);
        return Ok(new { Success = true, Data = result, Message = "تم جلب أهداف العروض بنجاح." });
    }
}