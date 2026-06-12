using API._ٌRequests;
using Application.Features.Customers.Commands.CreateCustomers;
using Application.Features.Customers.Commands.DeactivateCustomers;
using Application.Features.Customers.Commands.ReactivateCustomers;
using Application.Features.Customers.Commands.UpdateCustomers;
using Application.Features.Customers.Queries.GetAllCustomerBalances;
using Application.Features.Customers.Queries.GetAllCustomers;
using Application.Features.Customers.Queries.GetCustomerById;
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
            var command = new CreateCustomerCommand(request.Name, request.Phone, request.CreditLimitYER, request.CreditLimitSAR);
            var result = await _mediator.Send(command);

            return Ok(new { Success = true, Data = result, Message = "تم إنشاء العميل بنجاح." });
        }

        [HttpPut("{id}")]
        [Authorize(Policy = "UPDATE_CUSTOMER")]
        public async Task<IActionResult> UpdateCustomer(int id, [FromBody] UpdateCustomerRequest request)
        {
            var command = new UpdateCustomerCommand(id, request.Name, request.Phone, request.CreditLimitYER, request.CreditLimitSAR);
            var result = await _mediator.Send(command);
            return Ok(new { Success = true, Data = result, Message = "تم تعديل العميل بنجاح." });
        }

        [HttpPut("{id}/reactivate")]
        [Authorize(Policy = "REACTIVATE_CUSTOMER")]
        public async Task<IActionResult> ReactivateCustomer(int id)
        {
            var result = await _mediator.Send(new ReactivateCustomerCommand(id));
            return Ok(new { Success = true, Data = result, Message = "تم إعادة تفعيل العميل بنجاح." });
        }
        [HttpDelete("{id}")]
        [Authorize(Policy = "DEACTIVATE_CUSTOMER")]
        public async Task<IActionResult> DeactivateCustomer(int id)
        {
            var result = await _mediator.Send(new DeactivateCustomerCommand(id));
            return Ok(new { Success = true, Data = result, Message = "تم إيقاف العميل بنجاح." });
        }

        [HttpGet("search")]
        [Authorize(Policy = "SEARCH_CUSTOMERS")]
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
            var result = await _mediator.Send(new GetAllCustomerBalancesQuery());
            return Ok(new { Success = true, Data = result, Message = "تم جلب أرصدة العملاء بنجاح." });
        }

        [HttpGet("{id}")]
        [Authorize(Policy = "GET_CUSTOMER_BY_ID")]
        public async Task<IActionResult> GetCustomerById(int id)
        {
            var result = await _mediator.Send(new GetCustomerByIdQuery(id));
            return Ok(new { Success = true, Data = result, Message = "تم جلب تفاصيل العميل بنجاح." });
        }
    }
}