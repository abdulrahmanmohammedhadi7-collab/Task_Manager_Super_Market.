using API._ٌRequests;
using API.Requests;
using Application.Features.Customers.Commands.CreateCustomers;
using Application.Features.Customers.Commands.DeactivateCustomers;
using Application.Features.Customers.Commands.ReactivateCustomers;
using Application.Features.Customers.Commands.UpdateCustomers;
using Application.Features.Customers.Queries.GetAllCustomers;
using Application.Features.Customers.Queries.GetCustomerById;
using Application.Features.OpeningBalances.Commands.CreateOpeningBalance;
using Application.Features.OpeningBalances.Commands.DeactivateOpeningBalance;
using Application.Features.OpeningBalances.Commands.UpdateOpeningBalance;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CustomersController : ControllerBase
    {
        private readonly IMediator _mediator;
        public CustomersController(IMediator mediator) => _mediator = mediator;


        [HttpPost]
        [Authorize(Policy = "CREATE_CUSTOMER")]
        public async Task<IActionResult> CreateCustomer([FromBody] CreateCustomerRequest request)
        {
            var command = new CreateCustomerCommand(request.Name, request.Phone, request.CreditLimit);
            var result = await _mediator.Send(command);

            if (!result.IsSuccess)
            {
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            }

            return StatusCode(result.StatusCode, new { Success = true, Data = result.Data ,Message = result.Message });
        }

        [HttpPut("{id}")]
        [Authorize(Policy = "UPDATE_CUSTOMER")]
        public async Task<IActionResult> UpdateCustomer(int id, [FromBody] UpdateCustomerRequest request)
        {
            var command = new UpdateCustomerCommand(id, request.Name, request.Phone, request.CreditLimit);
            var result = await _mediator.Send(command);

            if (!result.IsSuccess)
            {
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            }

            return StatusCode(result.StatusCode,new { Success = true, Message = result.Message });
        }

        [HttpPut("{id}/reactivate")]
        [Authorize(Policy = "REACTIVATE_CUSTOMER")]
        public async Task<IActionResult> ReactivateCustomer(int id)
        {
            var result = await _mediator.Send(new ReactivateCustomerCommand(id));

            if (!result.IsSuccess)
            {
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            }

            return StatusCode(result.StatusCode, new { Success = true, Message = result.Message });
        }
        [HttpPut("{id}/deactivate")]
        [Authorize(Policy = "DEACTIVATE_CUSTOMER")]
        public async Task<IActionResult> DeactivateCustomer(int id)
        {
            var result = await _mediator.Send(new DeactivateCustomerCommand(id));

            if (!result.IsSuccess)
            {
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            }

            return StatusCode(result.StatusCode, new { Success = true, Message = result.Message });
        }

        [HttpGet("GetCustomers")]
        [Authorize(Policy = "VIEW_ALL_CUSTOMERS")]
        public async Task<IActionResult> GetCustomers()
        {
            var query = new GetCustomersQuery();
            var customers = await _mediator.Send(query);

            return Ok(new { Success = true, Data = customers });
        }

        [HttpGet("balances")]
        [Authorize(Policy = "GET_CUSTOMER_BALANCES")]
        public async Task<IActionResult> GetCustomerBalances()
        {
            var result = await _mediator.Send(new GetCustomersQuery());
            return Ok(new { Success = true, Data = result, Message = "تم جلب أرصدة العملاء بنجاح." });
        }

        [HttpGet("{id}")]
        [Authorize(Policy = "GET_CUSTOMER_BY_ID")]
        public async Task<IActionResult> GetCustomerById(int id)
        {
            var result = await _mediator.Send(new GetCustomerByIdQuery(id));
            
            if (!result.IsSuccess)
            {
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            }

            return StatusCode(result.StatusCode, new { Success = true, Data = result.Data ,Message = result.Message });
        }


        // ==========================================
        // 2️⃣ عمليات الأرصدة الافتتاحية للعميل (Nested Resources)
        // ==========================================

        [HttpPost("{id:int}/opening-balances")]
        [Authorize(Policy = "ADD_OPENING_BALANCE")]
        public async Task<IActionResult> AddOpeningBalance(int id, [FromBody] CreateOpeningBalanceRequest request)
        {
            var command = new CreateOpeningBalanceCommand(SupplierId: null, CustomerId: id, request.CurrencyId, request.Amount);
            var result = await _mediator.Send(command);

            if (!result.IsSuccess)
            {
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            }

            return StatusCode(result.StatusCode, new { Success = true, Data = result.Data, Message = result.Message });
        }

        [HttpPut("{id:int}/opening-balances/{balanceId:int}")]
        [Authorize(Policy = "UPDATE_OPENING_BALANCE")]
        public async Task<IActionResult> UpdateOpeningBalance(int id, int balanceId, [FromBody] UpdateOpeningBalanceRequest request)
        {
            var command = new UpdateOpeningBalanceCommand(balanceId, request.Amount);
            var result = await _mediator.Send(command);

            if (!result.IsSuccess)
            {
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            }

            return StatusCode(result.StatusCode, new { Success = true, Data = result.Data, Message = result.Message });
        }

        [HttpPut("{id:int}/opening-balances/{balanceId:int}/deactivate")]
        [Authorize(Policy = "DEACTIVATE_OPENING_BALANCE")]
        public async Task<IActionResult> DeactivateOpeningBalance(int id, int balanceId)
        {
            var command = new DeactivateOpeningBalanceCommand(balanceId);
            var result = await _mediator.Send(command);

            if (!result.IsSuccess)
            {
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            }

            return StatusCode(result.StatusCode, new { Success = true, Message = result.Message });
        }



    }
}