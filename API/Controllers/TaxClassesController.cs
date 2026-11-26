using API.Requests.TaxClasses;
using Application.Features.TaxClass.Commands.DeactivateTaxClass;
using Application.Features.TaxClass.Commands.ReactivateTaxClass;
using Application.Features.TaxClass.Commands.UpdateTaxClass;
using Application.Features.TaxClass.Queries.GetTaxClasses;
using Application.Features.TaxClasses.Queries.GetTaxRateHistory;
using Application.Features.TaxClassws.Commands.CreateTaxClass;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [Route("api/[controller]")]

    public class TaxClassesController : BaseApiController
    {
        private readonly IMediator _mediator;

        public TaxClassesController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [Authorize(Policy = "CREATE_TAX_CLASS")]
        [HttpPost]
        public async Task<IActionResult> CreateTaxClass([FromBody] CreateTaxClassRequest request)
        {
            var command = new CreateTaxClassCommand(request.ClassName, request.CalculationType,request.DefaultRate, request.Description);
            var result = await _mediator.Send(command);

            return HandleResult(result);
        }


        [Authorize(Policy = "UPDATE_TAX_CLASS")]
        [HttpPut("{id:int}")]
        public async Task<IActionResult> UpdateTaxClass(int id, [FromBody] UpdateTaxClassRequest request)
        {
            var command = new UpdateTaxClassCommand(id, request.ClassName, request.NewRate, request.Description);
            var result = await _mediator.Send(command);

            return HandleResult(result);

        }

        [Authorize(Policy = "DEACTIVATE_TAX_CLASS")]
        [HttpPut("{id:int}/deactivate")]
        public async Task<IActionResult> DeactivateTaxClass(int id)
        {

            var command = new DeactivateTaxClassCommand(id);
            var result = await _mediator.Send(command);
            return HandleResult(result);

        }

        [Authorize(Policy = "REACTIVATE_TAX_CLASS")]
        [HttpPut("{id:int}/reactivate")]
        public async Task<IActionResult> Reactivate(int id)
        {
            var command = new ReactivateTaxClassCommand(id);
            var result = await _mediator.Send(command);

            return HandleResult(result);

        }

        [HttpGet]
        [Authorize(Policy = "VIEW_TAX_CLASSES")]

        public async Task<IActionResult> GetTaxClasses()
        {
            var query = new GetTaxClassesQuery();

            var result = await _mediator.Send(query);

            return HandleResult(result);
        }



        [HttpGet("{id:int}/history")]
        [Authorize(Policy = "VIEW_TAX_CLASSES")]
        public async Task<IActionResult> GetHistory(int id, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetTaxRateHistoryQuery(id), cancellationToken);
            return HandleResult(result);
        }

      

    }
}
