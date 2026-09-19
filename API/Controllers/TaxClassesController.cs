using API.Requests;
using Application.Features.TaxClass.Commands.CreateTaxClass;
using Application.Features.TaxClass.Commands.DeactivateTaxClass;
using Application.Features.TaxClass.Commands.ReactivateTaxClass;
using Application.Features.TaxClass.Commands.UpdateTaxClass;
using Application.Features.TaxClass.Queries.GetTaxClasses;
using Application.Features.TaxClass.TaxRateHistory.Commands.AddTaxRate;
using Application.Features.TaxClass.TaxRateHistory.Commands.DeactivateTaxRate;
using Application.Features.TaxClass.TaxRateHistory.Queries.GetCurrentTaxRates;
using Application.Features.TaxClass.TaxRateHistory.Queries.GetTaxRateHistory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [ApiController]
    [Route("api/tax-classes")]
    [Authorize(Policy = "MANAGE_TAXES")]

    public class TaxClassesController : ControllerBase
    {
        private readonly IMediator _mediator;

        public TaxClassesController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpPost]
        public async Task<IActionResult> CreateTaxClass([FromBody] CreateTaxClassRequest request)
        {
            var command = new CreateTaxClassCommand(request.ClassName, request.CalculationType,request.DefaultRate, request.Description);
            var result = await _mediator.Send(command);

            if (!result.IsSuccess)
            {
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            }

            return StatusCode(result.StatusCode, new { Success = true, Data = result.Data, Message = result.Message });
        }


        [HttpPut("{id:int}")]
        public async Task<IActionResult> UpdateTaxClass(int id, [FromBody] UpdateTaxClassRequest request)
        {
            var command = new UpdateTaxClassCommand(id, request.ClassName, request.CalculationType,request.DefaultRate, request.Description);
            var result = await _mediator.Send(command);

            if (!result.IsSuccess)
            {
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            }

            return StatusCode(result.StatusCode, new { success = true, message = result.Message });

        }

        [HttpPut("{id:int}/deactivate")]
        public async Task<IActionResult> DeactivateTaxClass(int id)
        {

            var command = new DeactivateTaxClassCommand(id);
            var result = await _mediator.Send(command);

            if (!result.IsSuccess)
            {
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            }

            return StatusCode(result.StatusCode, new { Success = true, message = result.Message });

        }

        [HttpPut("{id:int}/reactivate")]
        public async Task<IActionResult> Reactivate(int id)
        {
            var command = new ReactivateTaxClassCommand(id);
            var result = await _mediator.Send(command);

            if (!result.IsSuccess)
            {
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            }

            return StatusCode(result.StatusCode, new { Success = true, message = result.Message });
        }

        [HttpGet]
        [Authorize] 
        public async Task<IActionResult> GetTaxClasses()
        {
            var query = new GetTaxClassesQuery();

            var data = await _mediator.Send(query);

            return Ok(new { Success = true, Data = data });
        }

        [HttpPost("{taxClassId:int}/rates")]
        [Authorize(Policy = "ADD_TAX_RATE")] // 🛡️ حصري للإدارة العليا
        public async Task<IActionResult> AddTaxRate(int taxClassId, [FromBody] AddTaxRateRequest request)
        {
            var command = new AddTaxRateCommand(taxClassId, request.RatePercentage);

            var result = await _mediator.Send(command);

            if (!result.IsSuccess)
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });

            return StatusCode(result.StatusCode, new { Success = true, Message = "تم تحديث نسبة الضريبة بنجاح.", Data = result.Data });
        }

        [HttpPut("rates/{rateId:int}/deactivate")]
        [Authorize(Policy = "DEACTIVATE_TAX_RATE")]
        public async Task<IActionResult> DeactivateTaxRate(int rateId)
        {
            var command = new DeactivateTaxRateCommand(rateId);
            var result = await _mediator.Send(command);

            if (!result.IsSuccess)
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });

            return StatusCode(result.StatusCode, new { Success = true, Message = result.Message});
        }

        [HttpGet("rates/current")]
        [Authorize] 
        public async Task<IActionResult> GetCurrentTaxRates()
        {
            var command = new GetCurrentTaxRatesQuery();
            var data = await _mediator.Send(command);

            return Ok(new { Success = true, Data = data });
        }

        [HttpGet("{taxClassId:int}/rates/history")]
        [Authorize(Policy = "VIEW_TAX_RATE_HISTORY")]
        public async Task<IActionResult> GetTaxRateHistory(int taxClassId)
        {
            var command = new GetTaxRateHistoryQuery(taxClassId);
            var data = await _mediator.Send(command);
            return Ok(new { Success = true, Data = data });
        }

    }
}
