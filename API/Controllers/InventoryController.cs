using Application.Features.Inventory.Commands.AdjustInventoryStock;
using Application.Features.Inventory.Queries.GetInventoryBalancesPaged;
using Application.Features.Inventory.Queries.GetInventoryLogsPaged;
using Application.Features.Inventory.Queries.GetInventoryValuation;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [Route("api/[controller]")]

    public class InventoryController : BaseApiController
    {
        private readonly IMediator _mediator;
        public InventoryController(IMediator mediator) => _mediator = mediator;

        [HttpGet("balances")]
        [Authorize(Policy = "VIEW_INVENTORY_BALANCES")]
        public async Task<IActionResult> GetBalances(
            [FromQuery] GetInventoryBalancesPagedQuery query,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(query, cancellationToken);
            return HandleResult(result);
        }

        [HttpGet("valuation")]
        [Authorize(Policy = "VIEW_INVENTORY_VALUATION")]
        public async Task<IActionResult> GetValuation(
            [FromQuery] GetInventoryValuationQuery query,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(query, cancellationToken);
            return HandleResult(result);
        }

        [HttpGet("logs")]
        [Authorize(Policy = "VIEW_INVENTORY_LOGS")]
        public async Task<IActionResult> GetLogs(
            [FromQuery] GetInventoryLogsPagedQuery query,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(query, cancellationToken);
            return HandleResult(result);
        }

        [HttpPost("adjust")]
        [Authorize(Policy = "ADJUST_INVENTORY_STOCK")]
        public async Task<IActionResult> AdjustStock(
            [FromBody] AdjustInventoryStockRequest request,
            CancellationToken cancellationToken)
        {
            var command = new AdjustInventoryStockCommand(
                request.LocationId, request.UnitId, request.QuantityChange,
                request.ReasonTypeId, request.Notes);

            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }
    }

    public sealed record AdjustInventoryStockRequest(
        int LocationId,
        int UnitId,
        decimal QuantityChange,
        int ReasonTypeId,
        string Notes);
}
