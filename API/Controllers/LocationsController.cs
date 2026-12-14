using API.Requests.Periods_Registers_Locations;
using Application.Features.Locations.Commands.CreateLocation;
using Application.Features.Locations.Commands.DeactivateLocation;
using Application.Features.Locations.Commands.ReactivateLocation;
using Application.Features.Locations.Commands.UpdateLocation;
using Application.Features.Locations.Queries.GetLocationById;
using Application.Features.Locations.Queries.GetLocations;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [Route("api/[controller]")]
    public class LocationsController : BaseApiController
    {
        private readonly IMediator _mediator;
        public LocationsController(IMediator mediator) => _mediator = mediator;

        [HttpPost]
        [Authorize(Policy = "CREATE_LOCATION")]
        public async Task<IActionResult> CreateLocation([FromBody] CreateLocationRequest request,CancellationToken cancellationToken)
        {
            var command = new CreateLocationCommand(request.LocationName, request.LocationType);
            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{id:int}")]
        [Authorize(Policy = "UPDATE_LOCATION")]
        public async Task<IActionResult> UpdateLocation(int id,[FromBody] UpdateLocationRequest request,CancellationToken cancellationToken)
        {
            var command = new UpdateLocationCommand(id, request.LocationName, request.LocationType);
            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{id:int}/deactivate")]
        [Authorize(Policy = "DEACTIVATE_LOCATION")]
        public async Task<IActionResult> DeactivateLocation( int id,CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new DeactivateLocationCommand(id), cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{id:int}/reactivate")]
        [Authorize(Policy = "REACTIVATE_LOCATION")]
        public async Task<IActionResult> ReactivateLocation(int id,CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new ReactivateLocationCommand(id), cancellationToken);
            return HandleResult(result);
        }


        [HttpGet]
        [Authorize(Policy = "VIEW_ALL_LOCATIONS")]
        public async Task<IActionResult> GetLocations([FromQuery] GetLocationsQuery query,CancellationToken cancellationToken)
        {
            // إرسال نفس الطلب القادم من العميل إلى MediatR
            var result = await _mediator.Send(query, cancellationToken);

            return HandleResult(result);
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "VIEW_LOCATION_BY_ID")]
        public async Task<IActionResult> GetLocationById(int id,CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetLocationByIdQuery(id), cancellationToken);
            return HandleResult(result);
        }

    }

}
