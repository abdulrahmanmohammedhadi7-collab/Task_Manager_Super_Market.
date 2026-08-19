using API._ٌRequests;
using Application.Features.Currencies.ExchangeRates.Commands.AddExchangeRate;
using Application.Features.Currencies.ExchangeRates.Queries.GetCurrentExchangeRates;
using Application.Features.Currencies.ExchangeRates.Queries.GetExchangeRateHistory;
using Application.Features.Currencies.Queries.GetBaseCurrency;
using Application.Features.Currencies.Queries.GetCurrencies;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
public class CurrenciesController : ControllerBase
{
    private readonly IMediator _mediator;
    public CurrenciesController(IMediator mediator) => _mediator = mediator;


    // ==========================================
    // 1️⃣ استعلامات العملة (Currency Queries)
    // ==========================================

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> GetCurrencies() 
    {
        var result = await _mediator.Send(new GetCurrenciesQuery());
        return Ok(new { Success = true, Data = result });
    }

    [HttpGet("base")]
    [Authorize]
    public async Task<IActionResult> GetBaseCurrency()
    {
        var result = await _mediator.Send(new GetBaseCurrencyQuery());

        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
        }

        return StatusCode(result.StatusCode, new { Success = true, Data = result.Data, Message = result.Message });
    }

    // ==========================================
    // 2️⃣ عمليات واستعلامات أسعار الصرف (Exchange Rate Sub-Resource)
    // ==========================================

    [HttpPost("{currencyId:int}/exchange-rates")]
    [Authorize(Policy = "ADD_EXCHANGE_RATE")]
    public async Task<IActionResult> AddExchangeRate([FromBody] AddExchangeRateRequest request)
    {
        var command = new AddExchangeRateCommand(request.CurrencyId, request.RateToLocal);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
        }
        return StatusCode(result.StatusCode, new { Success = true, Message = result.Message });
    }


    [HttpGet("exchange-rates/current")]
    [Authorize]
    public async Task<IActionResult> GetCurrentRates()
    {
        var result = await _mediator.Send(new GetCurrentExchangeRatesQuery());
        return Ok(new { Success = true, Data = result, Message = "تم جلب أسعار الصرف الحالية بنجاح." });
    }


    [HttpGet("{currencyId:int}/exchange-rates/history")]
    [Authorize(Policy = "VIEW_RATE_HISTORY")]
    public async Task<IActionResult> GetHistory(int currencyId)
    {
        var query = new GetExchangeRateHistoryQuery(currencyId);
        var result = await _mediator.Send(query);
        return Ok(new { Success = true, Data = result, Message = "تم جلب سجل أسعار الصرف بنجاح." });
    }

}