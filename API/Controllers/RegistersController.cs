using API.Requests.Periods_Registers;
using Application.Features.Registers.Commands.CreateRegister;
using Application.Features.Registers.Commands.DeactivateRegister;
using Application.Features.Registers.Commands.ReactivateRegister;
using Application.Features.Registers.Commands.UpdateRegister;
using Application.Features.Registers.Queries.GetRegisterById;
using Application.Features.Registers.Queries.GetRegisters;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [Route("api/[controller]")]
    public class RegistersController : BaseApiController
    {
        private readonly IMediator _mediator;
        public RegistersController(IMediator mediator) => _mediator = mediator;

     
        // 1. إنشاء جهاز كاشير جديد
        [HttpPost]
        [Authorize(Policy = "CREATE_REGISTER")]
        public async Task<IActionResult> CreateRegister([FromBody] CreateRegisterRequest request,CancellationToken cancellationToken)
        {
            var command = new CreateRegisterCommand(request.RegisterName, request.LocationId);
            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }

        // 2. تعديل جهاز كاشير
        [HttpPut("{id:int}")]
        [Authorize(Policy = "UPDATE_REGISTER")]
        public async Task<IActionResult> UpdateRegister(int id,[FromBody] UpdateRegisterRequest request,CancellationToken cancellationToken)
        {
            var command = new UpdateRegisterCommand(id, request.RegisterName, request.LocationId);
            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }

        // 3. تعطيل جهاز كاشير
        [HttpPut("{id:int}/deactivate")]
        [Authorize(Policy = "DEACTIVATE_REGISTER")]
        public async Task<IActionResult> DeactivateRegister(
            int id,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new DeactivateRegisterCommand(id), cancellationToken);
            return HandleResult(result);
        }

        // 4. إعادة تفعيل جهاز كاشير
        [HttpPut("{id:int}/reactivate")]
        [Authorize(Policy = "REACTIVATE_REGISTER")]
        public async Task<IActionResult> ReactivateRegister(int id,CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new ReactivateRegisterCommand(id), cancellationToken);
            return HandleResult(result);
        }

        // 5. جلب كل أجهزة الكاشير مع الفلترة (للإدارة)
        [HttpGet]
        [Authorize(Policy = "VIEW_ALL_REGISTERS")]
        public async Task<IActionResult> GetRegisters([FromQuery] GetRegistersQuery query,CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(query, cancellationToken);
            return HandleResult(result);
        }

        // 6. جلب الأجهزة المتاحة لشاشة فتح الوردية
        [HttpGet("available")]
        [Authorize(Policy = "VIEW_AVAILABLE_REGISTERS")]
        public async Task<IActionResult> GetAvailableRegisters([FromQuery] int? locationId,CancellationToken cancellationToken)
        {
            // تمرير الموقع المحدد إلى الاستعلام
            var query = new GetRegistersQuery(locationId);

            var result = await _mediator.Send(query, cancellationToken);

            return HandleResult(result);
        }
        // 3. جلب تفاصيل جهاز كاشير واحد
        [HttpGet("{id:int}")]
        [Authorize(Policy = "VIEW_REGISTER_BY_ID")]
        public async Task<IActionResult> GetRegisterById(int id,CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetRegisterByIdQuery(id), cancellationToken);
            return HandleResult(result);
        }
    }

}
