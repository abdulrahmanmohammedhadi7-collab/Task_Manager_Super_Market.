using API.Requests;
using Application.Common.Models;
using Application.Features.FinancialAccounts.Commands.CreateAccount;
using Application.Features.FinancialAccounts.Commands.DeactivateAccount;
using Application.Features.FinancialAccounts.Commands.ReactivateAccount;
using Application.Features.FinancialAccounts.Commands.UpdateAccount;
using Application.Features.FinancialAccounts.Queries.GetAccounts;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/financial-accounts")] 
public class FinancialAccountsController : ControllerBase
{
    private readonly IMediator _mediator;
    public FinancialAccountsController(IMediator mediator) => _mediator = mediator;

    [HttpPost]
    [Authorize(Policy = "CREATE_FINANCIAL_ACCOUNT")]
    public async Task<IActionResult> CreateAccount([FromBody] CreateAccountRequest request)
    {
        var command = new CreateAccountCommand(request.AccountName, request.AccountTypeId, request.BaseCurrencyId);

        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
        }
        return StatusCode(result.StatusCode, new { Success = true,Data = result.Data ,Message = result.Message});
    }


    [HttpPut("{id}")] 
    [Authorize(Policy = "UPDATE_FINANCIAL_ACCOUNT")]
    public async Task<IActionResult> UpdateAccount(int id, [FromBody] UpdateAccountRequest request)
    {
        var command = new UpdateAccountCommand(id, request.AccountName, request.AccountTypeId, request.BaseCurrencyId);

        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
        }
        return StatusCode(result.StatusCode, new { Success = true, Message = result.Message});
    }

    [HttpPut("{id}/deactivate")]
    [Authorize(Policy = "DEACTIVATE_FINANCIAL_ACCOUNT")]
    public async Task<IActionResult> DeactivateAccount(int id)
    {
        var command = new DeactivateAccountCommand(id);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
        }

        return StatusCode(result.StatusCode, new { Success = true, Message = result.Message });
    }

    [HttpPut("{id}/reactivate")]
    [Authorize(Policy = "REACTIVATE_FINANCIAL_ACCOUNT")]
    public async Task<IActionResult> ReactivateAccount(int id)
    {
        var command = new ReactivateAccountCommand(id);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
        }

        return StatusCode(result.StatusCode, new { Success = true, Message = result.Message });
    }

    [HttpGet]
    [Authorize(Policy = "VIEW_FINANCIAL_ACCOUNTS")]
    public async Task<IActionResult> GetAccounts()
    {
        var query = new GetAccountsQuery();
        var accounts = await _mediator.Send(query);

        return Ok(new { Success = true, Data = accounts });
    }
}
