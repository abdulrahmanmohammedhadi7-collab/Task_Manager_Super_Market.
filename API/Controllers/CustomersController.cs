using API.Requests.Customer;
using API.Requests.OpeningBalances;
using Application.Features.Customers.Commands.CreateCustomerReceipt;
using Application.Features.Customers.Commands.CreateCustomers;
using Application.Features.Customers.Commands.DeactivateCustomers;
using Application.Features.Customers.Commands.ReactivateCustomers;
using Application.Features.Customers.Commands.UpdateCustomers;
using Application.Features.Customers.Queries.GetAllCustomers;
using Application.Features.Customers.Queries.GetCustomerById;
using Application.Features.Customers.Queries.GetCustomerUnpaidOrders;
using Application.Features.OpeningBalances.Commands.CreateOpeningBalance;
using Application.Features.OpeningBalances.Commands.DeactivateOpeningBalance;
using Application.Features.OpeningBalances.Commands.UpdateOpeningBalance;
using Application.Features.OpeningBalances.Queries.GetOpeningBalancesByParty;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [Route("api/[controller]")]

    public class CustomersController : BaseApiController
    {
        private readonly IMediator _mediator;
        public CustomersController(IMediator mediator) => _mediator = mediator;

        // ==========================================
        // 1️⃣ عمليات واستعلامات العميل الأساسية
        // ==========================================

        [HttpPost]
        [Authorize(Policy = "CREATE_CUSTOMER")]
        public async Task<IActionResult> CreateCustomer([FromBody] CreateCustomerRequest request, CancellationToken cancellationToken)
        {
            var command = new CreateCustomerCommand(request.Name, request.Phone, request.CreditLimit);
            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{id:int}")]
        [Authorize(Policy = "UPDATE_CUSTOMER")]
        public async Task<IActionResult> UpdateCustomer(int id, [FromBody] UpdateCustomerRequest request, CancellationToken cancellationToken)
        {
            var command = new UpdateCustomerCommand(id, request.Name, request.Phone, request.CreditLimit);
            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{id:int}/deactivate")]
        [Authorize(Policy = "DEACTIVATE_CUSTOMER")]
        public async Task<IActionResult> DeactivateCustomer(int id, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new DeactivateCustomerCommand(id), cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{id:int}/reactivate")]
        [Authorize(Policy = "REACTIVATE_CUSTOMER")]
        public async Task<IActionResult> ReactivateCustomer(int id, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new ReactivateCustomerCommand(id), cancellationToken);
            return HandleResult(result);
        }


        [HttpGet] // (أبقها [HttpGet("GetCustomers")] فقط لو الفرونت إند مربوط بالرابط القديم)
        [Authorize(Policy = "VIEW_ALL_CUSTOMERS")]
        public async Task<IActionResult> GetCustomers(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetCustomersQuery(), cancellationToken);
            return HandleResult(result);
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "GET_CUSTOMER_BY_ID")]
        public async Task<IActionResult> GetCustomerById(int id, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetCustomerByIdQuery(id), cancellationToken);
            return HandleResult(result);
        }


        // ==========================================
        // 2️⃣ عمليات واستعلامات سداد ديون العميل
        // ==========================================

        [HttpPost("{id:int}/receipts")]
        [Authorize(Policy = "CREATE_CUSTOMER_RECEIPT")]
        public async Task<IActionResult> CreateCustomerReceipt(int id, [FromBody] CreateCustomerReceiptRequest request, CancellationToken cancellationToken)
        {
            var paymentsDto = request.Payments
                .Select(p => new ReceiptPaymentCommand(
                    MethodId: p.MethodId,
                    AccountId: p.AccountId,
                    CurrencyId: p.CurrencyId,
                    Amount: p.Amount,
                    ReferenceNumber: p.ReferenceNumber))
                .ToList();

            var command = new CreateCustomerReceiptCommand(
                IdempotencyKey: request.IdempotencyKey,
                PeriodId: request.PeriodId,
                CustomerId: id,
                Notes: request.Notes,
                Payments: paymentsDto,
                SpecificInvoiceIdsToPay: request.SpecificInvoiceIdsToPay);

            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }

        [HttpGet("{id:int}/unpaid-orders")]
        [Authorize(Policy = "CREATE_CUSTOMER_RECEIPT")] // (أو أي صلاحية مخصصة لعرض فواتير العميل المعلقة)
        public async Task<IActionResult> GetCustomerUnpaidOrders(int id, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetCustomerUnpaidOrdersQuery(id), cancellationToken);
            return HandleResult(result);
        }

        // ==========================================
        // 3️⃣ عمليات واستعلام الأرصدة الافتتاحية للعميل (Nested Resources)
        // ==========================================

        [HttpGet("{id:int}/opening-balances")]
        [Authorize(Policy = "GET_CUSTOMER_BY_ID")]
        public async Task<IActionResult> GetOpeningBalances(int id, [FromQuery] bool? isActive = true, CancellationToken cancellationToken = default)
        {
            var result = await _mediator.Send(new GetOpeningBalancesByPartyQuery(CustomerId: id, IsActive: isActive), cancellationToken);
            return HandleResult(result);
        }

        [HttpPost("{id:int}/opening-balances")]
        [Authorize(Policy = "ADD_OPENING_BALANCE")]
        public async Task<IActionResult> AddOpeningBalance(int id, [FromBody] CreateOpeningBalanceRequest request, CancellationToken cancellationToken)
        {
            var command = new CreateOpeningBalanceCommand(SupplierId: null, CustomerId: id, request.CurrencyId, request.Amount);
            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{id:int}/opening-balances/{balanceId:int}")]
        [Authorize(Policy = "UPDATE_OPENING_BALANCE")]
        public async Task<IActionResult> UpdateOpeningBalance(int id, int balanceId, [FromBody] UpdateOpeningBalanceRequest request,
            CancellationToken cancellationToken)
        {
            var command = new UpdateOpeningBalanceCommand(balanceId, request.Amount, CustomerId: id);
            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{id:int}/opening-balances/{balanceId:int}/deactivate")]
        [Authorize(Policy = "DEACTIVATE_OPENING_BALANCE")]
        public async Task<IActionResult> DeactivateOpeningBalance(int id, int balanceId, CancellationToken cancellationToken)
        {
            var command = new DeactivateOpeningBalanceCommand(balanceId, CustomerId: id);
            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }
    }
}