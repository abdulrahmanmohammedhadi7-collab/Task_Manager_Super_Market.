using API.Requests.FinancialAccounts;
using Application.Features.FinancialAccounts.Commands.CreateAccount;
using Application.Features.FinancialAccounts.Commands.DeactivateAccount;
using Application.Features.FinancialAccounts.Commands.ReactivateAccount;
using Application.Features.FinancialAccounts.Commands.UpdateAccount;
using Application.Features.FinancialAccounts.Queries.GetAccounts;
using Application.Features.FinancialAccounts.Queries.GetFinancialAccountById;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;


namespace API.Controllers
{
    [Route("api/[controller]")]

    public class FinancialAccountsController : BaseApiController
    {
        private readonly IMediator _mediator;
        public FinancialAccountsController(IMediator mediator) => _mediator = mediator;

        [HttpPost]
        [Authorize(Policy = "CREATE_FINANCIAL_ACCOUNT")]
        public async Task<IActionResult> CreateAccount([FromBody] CreateAccountRequest request)
        {
            var command = new CreateFinancialAccountCommand(request.AccountName, request.AccountTypeId, request.BaseCurrencyId);

            var result = await _mediator.Send(command);
            return HandleResult(result);
        }


        [HttpPut("{id}")]
        [Authorize(Policy = "UPDATE_FINANCIAL_ACCOUNT")]
        public async Task<IActionResult> UpdateAccount(int id, [FromBody] UpdateAccountRequest request)
        {
            var command = new UpdateFinancialAccountCommand(id, request.AccountName, request.AccountTypeId, request.BaseCurrencyId);
            var result = await _mediator.Send(command);

            return HandleResult(result);

        }

        [HttpPut("{id}/deactivate")]
        [Authorize(Policy = "DEACTIVATE_FINANCIAL_ACCOUNT")]
        public async Task<IActionResult> DeactivateAccount(int id)
        {
            var command = new DeactivateFinancialAccountCommand(id);
            var result = await _mediator.Send(command);

            return HandleResult(result);

        }

        [HttpPut("{id}/reactivate")]
        [Authorize(Policy = "REACTIVATE_FINANCIAL_ACCOUNT")]
        public async Task<IActionResult> ReactivateAccount(int id)
        {
            var command = new ReactivateFinancialAccountCommand(id);
            var result = await _mediator.Send(command);

            return HandleResult(result);

        }

        [HttpGet]
        [Authorize(Policy = "VIEW_FINANCIAL_ACCOUNTS")]
        public async Task<IActionResult> GetAccounts()
        {
            var query = new GetFinancialAccountsQuery();
            var result = await _mediator.Send(query);

            return HandleResult(result);

        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "VIEW_FINANCIAL_ACCOUNTS_By_ID")]
        public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetFinancialAccountByIdQuery(id), cancellationToken);
            return HandleResult(result);
        }

    }
}