using API.Requests.Order;
using API.Requests.Orders_Returnes;
using Application.Features.Orders.Commands.CancelOrder;
using Application.Features.Orders.Commands.CreateOrder;
using Application.Features.Orders.OrderReturns.Commands.CancelOrderReturn;
using Application.Features.Orders.OrderReturns.Commands.CreateOrderReturn;
using Application.Features.Orders.OrderReturns.Queries.GetOrderReturnDetails;
using Application.Features.Orders.OrderReturns.Queries.GetOrderReturnsPaged;
using Application.Features.Orders.Queries.GetOrderById;
using Application.Features.Orders.Queries.GetOrdersPaged;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [Route("api/[controller]")]
    public class OrdersController : BaseApiController
    {
        private readonly IMediator _mediator;
        public OrdersController(IMediator mediator) => _mediator = mediator;

        // ==========================================
        // 🛒 1. عمليات المبيعات (Sales Commands)
        // ==========================================
        [HttpPost]
        [Authorize(Policy = "CREATE_ORDER")]
        public async Task<IActionResult> CreateOrder([FromBody] CreateOrderRequest request)
        {
            var details = request.Details.Select(d => new CreateOrderDetailCommand( d.UnitId, d.Quantity)).ToList();

            var payments = request.Payments?.Select(p => new CreateOrderPaymentCommand(p.MethodId,p.AccountId,p.CurrencyId,p.Amount,p.ReferenceNumber,p.Notes)).ToList();

            var command = new CreateOrderCommand(request.IdempotencyKey,request.PeriodId,request.CustomerId,request.Notes,details,payments);

            var result = await _mediator.Send(command);
            return HandleResult(result);
        }

        [HttpPut("{id:int}/cancel")]
        [Authorize(Policy = "CANCEL_ORDER")]
        public async Task<IActionResult> CancelOrder(int id,[FromBody] CancelOrderRequest? request,CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new CancelOrderCommand(id, request?.Reason), cancellationToken);
            return HandleResult(result);
        }

        // ==========================================
        // 🔄 2. عمليات المرتجعات (Returns Commands)
        // ==========================================
        [HttpPost("{orderId:int}/returns")]
        [Authorize(Policy = "CREATE_ORDER_RETURN")]
        public async Task<IActionResult> CreateOrderReturn(int orderId, [FromBody] CreateOrderReturnRequest request)
        {
            var items = request.Items.Select(i => new OrderReturnItemCommand(i.OrderDetailId,i.QuantityReturned,i.DamagedQuantity,i.ReasonTypeId)).ToList();

            var command = new CreateOrderReturnCommand(request.IdempotencyKey,orderId,request.PeriodId, request.Notes,items);

            var result = await _mediator.Send(command);
            return HandleResult(result);
        }


        [HttpPut("returns/{id:int}/cancel")]
        [Authorize(Policy = "CANCEL_ORDER_RETURN")]
        public async Task<IActionResult> CancelOrderReturn(int id,[FromBody] CancelOrderRequest? request,CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new CancelOrderReturnCommand(id, request?.Reason), cancellationToken);
            return HandleResult(result);
        }

        // ==========================================
        // 🔍 3. استعلامات المبيعات (Sales Queries)
        // ==========================================
        [HttpGet]
        [Authorize(Policy = "VIEW_ORDERS")]
        public async Task<IActionResult> GetOrders([FromQuery] GetOrdersPagedQuery query)
        {
            var result = await _mediator.Send(query);
            return HandleResult(result);
        }

        // 🌟 دمج مسار البحث بالرقم التسلسلي أو رقم الفاتورة المطبوع 🌟
        [HttpGet("{idOrReceipt}")]
        [Authorize(Policy = "VIEW_ORDER_DETAILS")]
        public async Task<IActionResult> GetOrderDetails(string idOrReceipt)
        {
            int? orderId = null;
            string? receiptNumber = null;

            // إذا كان المدخل رقماً فقط، نعتبره OrderId، وإلا نعتبره ReceiptNumber (INV-XXX)
            if (int.TryParse(idOrReceipt, out int parsedId))
                orderId = parsedId;
            else
                receiptNumber = idOrReceipt;

            var result = await _mediator.Send(new GetOrderDetailsQuery(orderId, receiptNumber));
            return HandleResult(result);
        }

        // ==========================================
        // 🔍 4. استعلامات المرتجعات (Returns Queries)
        // ==========================================
        [HttpGet("returns")]
        [Authorize(Policy = "VIEW_ORDER_RETURNS")]
        public async Task<IActionResult> GetOrderReturns([FromQuery] GetOrderReturnsPagedQuery query)
        {
            var result = await _mediator.Send(query);
            return HandleResult(result);
        }

        // 🌟 دمج مسار البحث بالرقم التسلسلي أو رقم إيصال المرتجع 🌟
        [HttpGet("returns/{idOrReturnNumber}")]
        [Authorize(Policy = "VIEW_ORDER_RETURN_DETAILS")]
        public async Task<IActionResult> GetOrderReturnDetails(string idOrReturnNumber)
        {
            int? returnId = null;
            string? returnNumber = null;

            if (int.TryParse(idOrReturnNumber, out int parsedId))
                returnId = parsedId;
            else
                returnNumber = idOrReturnNumber;

            var result = await _mediator.Send(new GetOrderReturnDetailsQuery(returnId, returnNumber));
            return HandleResult(result);
        }
    }
}