using API._ٌRequests;
using API.Requests;
using Application.Features.ExchangeRates.Commands.AddExchangeRate;
using Application.Features.ExchangeRates.Queries.GetCurrentExchangeRates;
using Application.Features.ExchangeRates.Queries.GetExchangeRateHistory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ExchangeRatesController : ControllerBase
{
    private readonly IMediator _mediator;

    public ExchangeRatesController(IMediator mediator) => _mediator = mediator;

    [Authorize(Policy = "ADD_EXCHANGE_RATE")] 
    [HttpPost]
    public async Task<IActionResult> AddExchangeRate([FromBody] AddExchangeRateRequest request)
    {
        var command = new AddExchangeRateCommand(request.CurrencyId, request.RateToLocal);
        await _mediator.Send(command);

        return Ok(new { Success = true, Message = "تم إضافة سعر الصرف الجديد وتحديث النظام بنجاح." });
    }

    [HttpGet("current")]
    [Authorize(Policy = "VIEW_CURRENT_EXCHANGE_RATES")]
    public async Task<IActionResult> GetCurrentRates()
    {
        var result = await _mediator.Send(new GetCurrentExchangeRatesQuery());
        return Ok(new { Success = true, Data = result, Message = "تم جلب أسعار الصرف الحالية بنجاح." });
    }

    [HttpGet("currency/{currencyId}")]
    [Authorize(Policy = "VIEW_EXCHANGE_RATE_HISTORY")]
    public async Task<IActionResult> GetHistory(int currencyId) 
    {
        var query = new GetExchangeRateHistoryQuery(currencyId);
        var result = await _mediator.Send(query);
        return Ok(new { Success = true, Data = result, Message = "تم جلب سجل أسعار الصرف بنجاح." });
    }
}