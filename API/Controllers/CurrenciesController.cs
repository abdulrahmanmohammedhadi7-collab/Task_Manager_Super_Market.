using API.Controllers;
using API.Requests.Currencies;
using API.Requests.Currencies_ExchangeRate;
using Application.Features.Currencies.Commands.CreateCurrency;
using Application.Features.Currencies.Commands.DeactivateCurrency;
using Application.Features.Currencies.Commands.ReactivateCurrency;
using Application.Features.Currencies.Commands.UpdateCurrency;
using Application.Features.Currencies.ExchangeRates.Commands.AddExchangeRate;
using Application.Features.Currencies.ExchangeRates.Queries.GetCurrentExchangeRates;
using Application.Features.Currencies.ExchangeRates.Queries.GetExchangeRateHistory;
using Application.Features.Currencies.Queries.GetBaseCurrency;
using Application.Features.Currencies.Queries.GetCurrencies;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

[Route("api/[controller]")]
public class CurrenciesController : BaseApiController
{
    private readonly IMediator _mediator;
    public CurrenciesController(IMediator mediator) => _mediator = mediator;
  
    // ==========================================
    // 1. عمليات واستعلامات أسعار الصرف (Exchange Rate Sub-Resource)
    // ==========================================

    [HttpPost("{currencyId:int}/exchange-rates")]
    [Authorize(Policy = "ADD_EXCHANGE_RATE")]
    public async Task<IActionResult> AddExchangeRate([FromBody] AddExchangeRateRequest request)
    {
        var command = new AddExchangeRateCommand(request.CurrencyId, request.RateToLocal);
        var result = await _mediator.Send(command);

        return HandleResult(result);
    }


    [HttpGet("exchange-rates/current")]
    [Authorize]
    public async Task<IActionResult> GetCurrentRates()
    {
        var result = await _mediator.Send(new GetCurrentExchangeRatesQuery());
        return HandleResult(result);
    }


    [HttpGet("{currencyId:int}/exchange-rates/history")]
    [Authorize(Policy = "VIEW_RATE_HISTORY")]
    public async Task<IActionResult> GetHistory(int currencyId)
    {
        var query = new GetExchangeRateHistoryQuery(currencyId);
        var result = await _mediator.Send(query);

        return HandleResult(result);
    }

    // ==========================================
    // 2.  عمليات واستعلامات العملة  (Currency Queries and Operations)
    // ==========================================

    [HttpPost]
    [Authorize(Policy = "CREATE_CURRENCY")]
    public async Task<IActionResult> CreateCurrency([FromBody] CreateCurrencyRequest request,CancellationToken cancellationToken)
    {
        var command = new CreateCurrencyCommand(
            request.CurrencyCode,
            request.CurrencyName,
            request.Symbol,
            request.InitialExchangeRate);

        var result = await _mediator.Send(command, cancellationToken);
        return HandleResult(result);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = "UPDATE_CURRENCY")]
    public async Task<IActionResult> UpdateCurrency(int id,[FromBody] UpdateCurrencyRequest request,CancellationToken cancellationToken)
    {
        var command = new UpdateCurrencyCommand(
            id,
            request.CurrencyCode,
            request.CurrencyName,
            request.Symbol);

        var result = await _mediator.Send(command, cancellationToken);
        return HandleResult(result);
    }

    [HttpPut("{id:int}/deactivate")]
    [Authorize(Policy = "DEACTIVATE_CURRENCY")]
    public async Task<IActionResult> DeactivateCurrency(int id, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new DeactivateCurrencyCommand(id), cancellationToken);
        return HandleResult(result);
    }

    [HttpPut("{id:int}/reactivate")]
    [Authorize(Policy = "REACTIVATE_CURRENCY")]
    public async Task<IActionResult> ReactivateCurrency(int id, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new ReactivateCurrencyCommand(id), cancellationToken);
        return HandleResult(result);
    }



    [HttpGet]
    [Authorize]
    public async Task<IActionResult> GetCurrencies()
    {
        var result = await _mediator.Send(new GetCurrenciesQuery());
        return HandleResult(result);
    }

    [HttpGet("base")]
    [Authorize]
    public async Task<IActionResult> GetBaseCurrency()
    {
        var result = await _mediator.Send(new GetBaseCurrencyQuery());
        return HandleResult(result);
    }



}