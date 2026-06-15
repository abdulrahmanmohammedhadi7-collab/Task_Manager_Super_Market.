using API._ٌRequests;
using Application.Features.Currencies.Commands.CreateCurrency;
using Application.Features.Currencies.Commands.DeactivateCurrency;
using Application.Features.Currencies.Commands.ReactivateCurrency;
using Application.Features.Currencies.Commands.UpdateCurrency;
using Application.Features.Currencies.Queries.GetBaseCurrency;
using Application.Features.Currencies.Queries.GetCurrencies;
using Application.Features.Currencies.Queries.GetCurrencyById;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
public class CurrenciesController : ControllerBase
{
    private readonly IMediator _mediator;
    public CurrenciesController(IMediator mediator) => _mediator = mediator;

    [Authorize(Policy = "CREATE_CURRENCY")] 
    [HttpPost]
    public async Task<IActionResult> CreateCurrency([FromBody] CreateCurrencyRequest request)
    {
        var command = new CreateCurrencyCommand(request.CurrencyCode, request.CurrencyName, request.Symbol);
        var currencyId = await _mediator.Send(command);
        return Ok(new { Success = true, Message = "تم إضافة العملة بنجاح.", Data = currencyId });
    }

    [Authorize(Policy = "UPDATE_CURRENCY")]
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateCurrency(int id, [FromBody] UpdateCurrencyRequest request)
    {
        var command = new UpdateCurrencyCommand(id, request.CurrencyCode, request.CurrencyName, request.Symbol);
        await _mediator.Send(command);
        return Ok(new { Success = true, Message = "تم تعديل العملة بنجاح." });
    }


    [Authorize(Policy = "DEACTIVATE_CURRENCY")]
    [HttpPut("{id}/deactivate")]
    public async Task<IActionResult> DeactivateCurrency(int id)
    {
        var command = new DeactivateCurrencyCommand(id);
        var response = await _mediator.Send(command);

        // نرجع כود 200 OK עם הـ Message الذكية القادمة מن הـ Handler
        return Ok(new {  response.Success,response.Message});
    }

    [Authorize(Policy = "REACTIVATE_CURRENCY")]
    [HttpPut("{id}/reactivate")]
    public async Task<IActionResult> ReactivateCurrency(int id)
    {
        var command = new ReactivateCurrencyCommand(id);
        var response = await _mediator.Send(command);

        return Ok(new {response.Success,response.Message });
    }

    [Authorize(Policy = "VIEW_CURRENCIES")]
    [HttpGet]
    public async Task<IActionResult> GetCurrencies() 
    {
        var result = await _mediator.Send(new GetCurrenciesQuery());
        return Ok(new { Success = true, Data = result });
    }

    [Authorize(Policy = "VIEW_CURRENCY_DETAILS")]
    [HttpGet("{id:int}")] // הـ ID كـ Parameter
    public async Task<IActionResult> GetCurrencyById(int id)
    {
        var result = await _mediator.Send(new GetCurrencyByIdQuery(id));
        return Ok(new { Success = true, Data = result });
    }

    [Authorize]
    [HttpGet("base")] 
    public async Task<IActionResult> GetBaseCurrency()
    {
        var result = await _mediator.Send(new GetBaseCurrencyQuery());
        return Ok(new { Success = true, Data = result });
    }
}