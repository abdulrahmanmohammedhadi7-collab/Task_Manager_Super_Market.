using API.Requests.TransferOrder;
using Application.Features.TransferOrders.Commands.CancelTransferOrder;
using Application.Features.TransferOrders.Commands.CreateTransferOrder;
using Application.Features.TransferOrders.Queries.GetTransferOrderDetails;
using Application.Features.TransferOrders.Queries.GetTransferOrdersPaged;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [Route("api/[controller]")]

    public class TransferOrdersController : BaseApiController
    {
        private readonly IMediator _mediator;
        public TransferOrdersController(IMediator mediator) => _mediator = mediator;

        // 1. إنشاء إذن تحويل مخزني مباشر بين موقعين
        [HttpPost]
        [Authorize(Policy = "CREATE_TRANSFER_ORDER")]
        public async Task<IActionResult> CreateTransferOrder([FromBody] CreateTransferOrderRequest request,CancellationToken cancellationToken)
        {
            var itemsDto = request.Items
                .Select(i => new CreateTransferOrderItemCommand(
                    UnitId: i.UnitId,
                    Quantity: i.Quantity
                ))
                .ToList();

            var command = new CreateTransferOrderCommand(
                IdempotencyKey: request.IdempotencyKey,
                FromLocationId: request.FromLocationId,
                ToLocationId: request.ToLocationId,
                Notes: request.Notes,
                Items: itemsDto
            );

            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }

        // 2. إلغاء / عكس إذن تحويل مخزني خاطئ
        [HttpPut("{id:int}/cancel")]
        [Authorize(Policy = "CANCEL_TRANSFER_ORDER")]
        public async Task<IActionResult> CancelTransferOrder(int id,[FromBody] CancelTransferOrderRequest? request,CancellationToken cancellationToken)
        {
            var command = new CancelTransferOrderCommand(id, request?.Reason);
            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }


        // 3. جلب سجل أذون التحويل المخزني مع الفلترة والترقيم
        [HttpGet]
        [Authorize(Policy = "VIEW_ALL_TRANSFER_ORDERS")]
        public async Task<IActionResult> GetTransferOrdersPaged([FromQuery] GetTransferOrdersPagedQuery query,CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(query, cancellationToken);
            return HandleResult(result);
        }

        // 4. جلب تفاصيل إذن تحويل محدد بالـ ID
        [HttpGet("{id:int}")]
        [Authorize(Policy = "VIEW_TRANSFER_ORDER_DETAILS")]
        public async Task<IActionResult> GetTransferOrderById(int id,CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetTransferOrderDetailsQuery(TransferId: id), cancellationToken);
            return HandleResult(result);
        }

        // 3. جلب تفاصيل إذن تحويل محدد برقم الإذن المطبوع (مثال: TRF-0000001)
        [HttpGet("by-number/{transferNumber}")]
        [Authorize(Policy = "VIEW_TRANSFER_ORDER_DETAILS")]
        public async Task<IActionResult> GetTransferOrderByNumber(string transferNumber,CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetTransferOrderDetailsQuery(TransferNumber: transferNumber), cancellationToken);
            return HandleResult(result);
        }

    
    }

  }
