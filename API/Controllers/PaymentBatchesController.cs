using Application.Features.PaymentBatches.Commands;
using Application.Features.PaymentBatches.Queries.GetPaymentBatchDetails;
using Application.Features.PaymentBatches.Queries.GetPaymentBatchesPaged;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [Route("api/[controller]")]

    public class PaymentBatchesController : BaseApiController
    {
        private readonly IMediator _mediator;
        public PaymentBatchesController(IMediator mediator) => _mediator = mediator;

        [HttpGet]
        [Authorize(Policy = "VIEW_PAYMENT_BATCHES")]
        public async Task<IActionResult> GetPaymentBatchesPaged(
            [FromQuery] GetPaymentBatchesPagedQuery query,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(query, cancellationToken);
            return HandleResult(result);
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "VIEW_PAYMENT_BATCHES")]
        public async Task<IActionResult> GetPaymentBatchDetails(
            int id,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetPaymentBatchDetailsQuery(id), cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{id:int}/cancel")]
        [Authorize(Policy = "CANCEL_PAYMENT_BATCH")]
        public async Task<IActionResult> CancelPaymentBatch(
            int id,
            [FromBody] CancelPaymentBatchRequest? request,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new CancelPaymentBatchCommand(id, request?.Reason), cancellationToken);
            return HandleResult(result);
        }
    }

    public sealed record CancelPaymentBatchRequest(string? Reason = null);
}
