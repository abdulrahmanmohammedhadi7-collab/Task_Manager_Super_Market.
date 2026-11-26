using API.Requests.Purchase_ٌReturns;
using Application.Features.PurchaseInvoices.Commands.CancelPurchaseInvoice;
using Application.Features.PurchaseInvoices.Commands.CreatePurchaseInvoice;
using Application.Features.PurchaseInvoices.PurchaseReturns.Commands.CancelPurchaseReturn;
using Application.Features.PurchaseInvoices.PurchaseReturns.Commands.CreatePurchaseReturn;
using Application.Features.PurchaseInvoices.PurchaseReturns.Queries.GetPurchaseReturnDetails;
using Application.Features.PurchaseInvoices.PurchaseReturns.Queries.GetPurchaseReturnsPaged;
using Application.Features.PurchaseInvoices.Queries.GetPurchaseInvoiceDetails;
using Application.Features.PurchaseInvoices.Queries.GetPurchaseInvoicesPaged;
using Application.Features.Suppliers.Queries.GetSupplierUnpaidInvoices;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [Route("api/[controller]")]

    public class PurchasesController : BaseApiController
    {
        private readonly IMediator _mediator;
        public PurchasesController(IMediator mediator) => _mediator = mediator;

        // ==========================================
        // 1️⃣ فواتير المشتريات (Purchase Invoices)
        // ==========================================

        [HttpGet]
        [Authorize(Policy = "VIEW_ALL_PURCHASE_INVOICES")]
        public async Task<IActionResult> GetPurchaseInvoicesPaged(
            [FromQuery] GetPurchaseInvoicesPagedQuery query,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(query, cancellationToken);
            return HandleResult(result);
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "GET_PURCHASE_INVOICE_DETAILS")]
        public async Task<IActionResult> GetPurchaseInvoiceById(
            int id,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetPurchaseInvoiceDetailsQuery(InvoiceId: id), cancellationToken);
            return HandleResult(result);
        }

        [HttpGet("by-number/{invoiceNumber}")]
        [Authorize(Policy = "GET_PURCHASE_INVOICE_DETAILS")]
        public async Task<IActionResult> GetPurchaseInvoiceByNumber(
            string invoiceNumber,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetPurchaseInvoiceDetailsQuery(InvoiceNumber: invoiceNumber), cancellationToken);
            return HandleResult(result);
        }

        [HttpGet("supplier/{supplierId:int}/unpaid")]
        [Authorize(Policy = "VIEW_SUPPLIER_UNPAID_INVOICES")]
        public async Task<IActionResult> GetSupplierUnpaidInvoices(
            int supplierId,
            [FromQuery] int? currencyId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetSupplierUnpaidInvoicesQuery(supplierId, currencyId), cancellationToken);
            return HandleResult(result);
        }

        [HttpPost]
        [Authorize(Policy = "CREATE_PURCHASE_INVOICE")]
        public async Task<IActionResult> CreatePurchaseInvoice(
            [FromBody] CreatePurchaseInvoiceRequest request,
            CancellationToken cancellationToken)
        {
            var itemsDto = request.Items
                .Select(i => new CreatePurchaseInvoiceItemDto(
                    UnitId: i.UnitId,
                    Quantity: i.Quantity,
                    BonusQuantity: i.BonusQuantity,
                    UnitPrice: i.UnitPrice,
                    DiscountAmount: i.DiscountAmount,
                    TaxPercentage: i.TaxPercentage,
                    ExpiryDate: i.ExpiryDate))
                .ToList();

            var paymentsDto = request.Payments?
                .Select(p => new CreatePurchasePaymentItemDto(
                    MethodId: p.MethodId,
                    AccountId: p.AccountId,
                    Amount: p.Amount,
                    ReferenceNumber: p.ReferenceNumber))
                .ToList();

            var command = new CreatePurchaseInvoiceCommand(
                IdempotencyKey: request.IdempotencyKey,
                InvoiceTypeId: request.InvoiceTypeId,
                SupplierId: request.SupplierId,
                LocationId: request.LocationId,
                CurrencyId: request.CurrencyId,
                ExchangeRate: request.ExchangeRate,
                PeriodId: request.PeriodId,
                SupplierInvoiceNo: request.SupplierInvoiceNo,
                Notes: request.Notes,
                Items: itemsDto,
                Payments: paymentsDto);

            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{id:int}/cancel")]
        [Authorize(Policy = "CANCEL_PURCHASE_INVOICE")]
        public async Task<IActionResult> CancelPurchaseInvoice(
            int id,
            [FromBody] CancelPurchaseInvoiceRequest? request,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new CancelPurchaseInvoiceCommand(id, request?.Reason), cancellationToken);
            return HandleResult(result);
        }

        // ==========================================
        // 2️⃣ مرتجعات المشتريات (Purchase Returns)
        // ==========================================

        [HttpGet("returns")]
        [Authorize(Policy = "VIEW_ALL_PURCHASE_RETURNS")]
        public async Task<IActionResult> GetPurchaseReturnsPaged(
            [FromQuery] GetPurchaseReturnsPagedQuery query,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(query, cancellationToken);
            return HandleResult(result);
        }

        [HttpGet("returns/{id:int}")]
        [Authorize(Policy = "GET_PURCHASE_RETURN_DETAILS")]
        public async Task<IActionResult> GetPurchaseReturnById(
            int id,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetPurchaseReturnDetailsQuery(PurchaseReturnId: id), cancellationToken);
            return HandleResult(result);
        }

        [HttpGet("returns/by-number/{returnNumber}")]
        [Authorize(Policy = "GET_PURCHASE_RETURN_DETAILS")]
        public async Task<IActionResult> GetPurchaseReturnByNumber(
            string returnNumber,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetPurchaseReturnDetailsQuery(ReturnNumber: returnNumber), cancellationToken);
            return HandleResult(result);
        }

        [HttpPost("returns")]
        [Authorize(Policy = "CREATE_PURCHASE_RETURN")]
        public async Task<IActionResult> CreatePurchaseReturn(
            [FromBody] CreatePurchaseReturnRequest request,
            CancellationToken cancellationToken)
        {
            var itemsDto = request.Items
                .Select(i => new CreatePurchaseReturnItemDto(
                    DetailId: i.DetailId,
                    ReasonTypeId: i.ReasonTypeId,
                    QuantityReturned: i.QuantityReturned))
                .ToList();

            var command = new CreatePurchaseReturnCommand(
                IdempotencyKey: request.IdempotencyKey,
                PurchaseInvoiceId: request.PurchaseInvoiceId,
                LocationId: request.LocationId,
                PeriodId: request.PeriodId,
                CashRefundAccountId: request.CashRefundAccountId,
                CashRefundMethodId: request.CashRefundMethodId,
                CashRefundReferenceNumber: request.CashRefundReferenceNumber,
                Notes: request.Notes,
                Items: itemsDto);

            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("returns/{id:int}/cancel")]
        [Authorize(Policy = "CANCEL_PURCHASE_RETURN")]
        public async Task<IActionResult> CancelPurchaseReturn(
            int id,
            [FromBody] CancelPurchaseInvoiceRequest? request,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new CancelPurchaseReturnCommand(id, request?.Reason), cancellationToken);
            return HandleResult(result);
        }
    }

    

  

}
