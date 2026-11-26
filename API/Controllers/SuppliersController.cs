using API.Controllers;
using API.Requests.OpeningBalances;
using API.Requests.Suppliers;
using Application.Features.OpeningBalances.Commands.CreateOpeningBalance;
using Application.Features.OpeningBalances.Commands.DeactivateOpeningBalance;
using Application.Features.OpeningBalances.Commands.UpdateOpeningBalance;
using Application.Features.OpeningBalances.Queries.GetOpeningBalancesByParty;
using Application.Features.Suppliers.Commands.CreateSupplierPayment;
using Application.Features.Suppliers.Commands.CreateSuppliers;
using Application.Features.Suppliers.Commands.DeactivateSuppliers;
using Application.Features.Suppliers.Commands.ReactivateSuppliers;
using Application.Features.Suppliers.Commands.UpdateSuppliers;
using Application.Features.Suppliers.Queries.GetAllSuppliers;
using Application.Features.Suppliers.Queries.GetSupplierByIdQuery;
using Application.Features.Suppliers.Queries.GetSupplierUnpaidInvoices;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;


[Route("api/[controller]")]

public class SuppliersController : BaseApiController
{
    private readonly IMediator _mediator;
    public SuppliersController(IMediator mediator) => _mediator = mediator;

    // ==========================================
    // 1️⃣ عمليات واستعلامات المورد الأساسية
    // ==========================================

    [HttpPost]
    [Authorize(Policy = "CREATE_SUPPLIER")]
    public async Task<IActionResult> CreateSupplier([FromBody] CreateSupplierRequest request,CancellationToken cancellationToken)
    {
        var command = new CreateSupplierCommand(request.Name, request.Phone, request.Notes, request.DefaultCurrencyId);
        var result = await _mediator.Send(command, cancellationToken);
        return HandleResult(result);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = "UPDATE_SUPPLIER")]
    public async Task<IActionResult> UpdateSupplier(int id,[FromBody] UpdateSupplierRequest request,CancellationToken cancellationToken)
    {
        var command = new UpdateSupplierCommand(id, request.Name, request.Phone, request.Notes, request.DefaultCurrencyId);
        var result = await _mediator.Send(command, cancellationToken);
        return HandleResult(result);
    }

    [HttpPut("{id:int}/deactivate")]
    [Authorize(Policy = "DEACTIVATE_SUPPLIER")]
    public async Task<IActionResult> DeactivateSupplier(int id, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new DeactivateSupplierCommand(id), cancellationToken);
        return HandleResult(result);
    }

    [HttpPut("{id:int}/reactivate")]
    [Authorize(Policy = "REACTIVATE_SUPPLIER")]
    public async Task<IActionResult> ReactivateSupplier(int id, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new ReactivateSupplierCommand(id), cancellationToken);
        return HandleResult(result);
    }


    [HttpGet]
    [Authorize(Policy = "VIEW_SUPPLIERS")]
    public async Task<IActionResult> GetSuppliers(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetSuppliersQuery(), cancellationToken);
        return HandleResult(result);
    }

    [HttpGet("{id:int}")]
    [Authorize(Policy = "VIEW_SUPPLIER_BY_ID")]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetSupplierByIdQuery(id), cancellationToken);
        return HandleResult(result);
    }

    // ==========================================
    // 2️⃣ عمليات واستعلامات سداد مديونية المورد
    // ==========================================


    [HttpPost("{id:int}/payments")]
    [Authorize(Policy = "CREATE_SUPPLIER_PAYMENT")]
    public async Task<IActionResult> CreateSupplierPayment(int id,[FromBody] CreateSupplierPaymentRequest request,CancellationToken cancellationToken)
    {
        var paymentsDto = request.Payments
            .Select(p => new SupplierPaymentLineDto(
                MethodId: p.MethodId,
                AccountId: p.AccountId,
                Amount: p.Amount,
                ReferenceNumber: p.ReferenceNumber))
            .ToList();

        var command = new CreateSupplierPaymentCommand(
            IdempotencyKey: request.IdempotencyKey,
            PeriodId: request.PeriodId,
            SupplierId: id,
            CurrencyId: request.CurrencyId,
            ExchangeRate: request.ExchangeRate,
            Notes: request.Notes,
            Payments: paymentsDto,
            SpecificInvoiceIdsToPay: request.SpecificInvoiceIdsToPay);

        var result = await _mediator.Send(command, cancellationToken);
        return HandleResult(result);
    }


    [HttpGet("{id:int}/unpaid-invoices")]
    [Authorize(Policy = "VIEW_SUPPLIER_UNPAID_INVOICES")]
    public async Task<IActionResult> GetSupplierUnpaidInvoices(int id, [FromQuery] int? currencyId, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetSupplierUnpaidInvoicesQuery(id, currencyId), cancellationToken);
        return HandleResult(result);
    }

    // ==========================================
    // 3️⃣ عمليات واستعلام الأرصدة الافتتاحية للمورد (Nested Resources)
    // ==========================================

    [HttpGet("{id:int}/opening-balances")]
    [Authorize(Policy = "VIEW_SUPPLIER_BY_ID")]
    public async Task<IActionResult> GetOpeningBalances(
        int id,
        [FromQuery] bool? isActive = true,
        CancellationToken cancellationToken = default)
    {
        var result = await _mediator.Send(new GetOpeningBalancesByPartyQuery(SupplierId: id, IsActive: isActive), cancellationToken);
        return HandleResult(result);
    }

    [HttpPost("{id:int}/opening-balances")]
    [Authorize(Policy = "ADD_OPENING_BALANCE")]
    public async Task<IActionResult> AddOpeningBalance(
        int id,
        [FromBody] CreateOpeningBalanceRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreateOpeningBalanceCommand(SupplierId: id, CustomerId: null, request.CurrencyId, request.Amount);
        var result = await _mediator.Send(command, cancellationToken);
        return HandleResult(result);
    }

    [HttpPut("{id:int}/opening-balances/{balanceId:int}")]
    [Authorize(Policy = "UPDATE_OPENING_BALANCE")]
    public async Task<IActionResult> UpdateOpeningBalance(
        int id,
        int balanceId,
        [FromBody] UpdateOpeningBalanceRequest request,
        CancellationToken cancellationToken)
    {
        var command = new UpdateOpeningBalanceCommand(balanceId, request.Amount, SupplierId: id);
        var result = await _mediator.Send(command, cancellationToken);
        return HandleResult(result);
    }

    [HttpPut("{id:int}/opening-balances/{balanceId:int}/deactivate")]
    [Authorize(Policy = "DEACTIVATE_OPENING_BALANCE")]
    public async Task<IActionResult> DeactivateOpeningBalance(
        int id,
        int balanceId,
        CancellationToken cancellationToken)
    {
        var command = new DeactivateOpeningBalanceCommand(balanceId, SupplierId: id);
        var result = await _mediator.Send(command, cancellationToken);
        return HandleResult(result);
    }
}