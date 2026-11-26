using Application.Features.CashTransactions.Commands.CancelCashTransaction;
using Application.Features.CashTransactions.Commands.CreateExpense;
using Application.Features.CashTransactions.Commands.RecordCapitalMovement;
using Application.Features.CashTransactions.Commands.TransferCash;
using Application.Features.CashTransactions.Queries.GetCashTransactionsPaged;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [Route("api/[controller]")]

    public class CashTransactionsController : BaseApiController
    {
        private readonly IMediator _mediator;
        public CashTransactionsController(IMediator mediator) => _mediator = mediator;

        [HttpGet]
        [Authorize(Policy = "VIEW_CASH_TRANSACTIONS")]
        public async Task<IActionResult> GetPaged(
            [FromQuery] GetCashTransactionsPagedQuery query,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(query, cancellationToken);
            return HandleResult(result);
        }

        [HttpPost("expenses")]
        [Authorize(Policy = "CREATE_EXPENSE")]
        public async Task<IActionResult> CreateExpense(
            [FromBody] CreateExpenseRequest request,
            CancellationToken cancellationToken)
        {
            var command = new CreateExpenseCommand(
                request.ExpenseCategoryId, request.AccountId, request.MethodId,
                request.CurrencyId, request.OriginalAmount, request.ExchangeRate,
                request.PeriodId, request.ReferenceNumber, request.Notes);

            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }

        [HttpPost("transfers")]
        [Authorize(Policy = "TRANSFER_CASH")]
        public async Task<IActionResult> TransferCash(
            [FromBody] TransferCashRequest request,
            CancellationToken cancellationToken)
        {
            var command = new TransferCashCommand(
                request.FromAccountId, request.ToAccountId, request.MethodId,
                request.CurrencyId, request.OriginalAmount, request.ExchangeRate,
                request.PeriodId, request.ReferenceNumber, request.Notes);

            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }

        [HttpPost("capital")]
        [Authorize(Policy = "RECORD_CAPITAL_MOVEMENT")]
        public async Task<IActionResult> RecordCapital(
            [FromBody] RecordCapitalRequest request,
            CancellationToken cancellationToken)
        {
            var command = new RecordCapitalMovementCommand(
                request.AccountId, request.MethodId, request.CurrencyId,
                request.OriginalAmount, request.ExchangeRate, request.IsDeposit,
                request.PeriodId, request.ReferenceNumber, request.Notes);

            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{id:int}/cancel")]
        [Authorize(Policy = "CANCEL_CASH_TRANSACTION")]
        public async Task<IActionResult> Cancel(
            int id,
            [FromBody] CancelCashTransactionRequest? request,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new CancelCashTransactionCommand(id, request?.Reason), cancellationToken);
            return HandleResult(result);
        }
    }

    public sealed record CreateExpenseRequest(
        int ExpenseCategoryId, int AccountId, int MethodId, int CurrencyId,
        decimal OriginalAmount, decimal? ExchangeRate, int? PeriodId,
        string? ReferenceNumber = null, string? Notes = null);

    public sealed record TransferCashRequest(
        int FromAccountId, int ToAccountId, int MethodId, int CurrencyId,
        decimal OriginalAmount, decimal? ExchangeRate, int? PeriodId,
        string? ReferenceNumber = null, string? Notes = null);

    public sealed record RecordCapitalRequest(
        int AccountId, int MethodId, int CurrencyId, decimal OriginalAmount,
        decimal? ExchangeRate, bool IsDeposit, int? PeriodId,
        string? ReferenceNumber = null, string Notes = "");

    public sealed record CancelCashTransactionRequest(string? Reason = null);
}
