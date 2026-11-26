using API.Requests.Roles;
using Application.Features.Roles.Commands.CreateRole;
using Application.Features.Roles.Commands.DeactivateRole;
using Application.Features.Roles.Commands.ReactivateRole;
using Application.Features.Roles.Commands.UpdateRole;
using Application.Features.Roles.Queries.GetAllRoles;
using Application.Features.Roles.Queries.GetPermissionTree;
using Application.Features.Roles.Queries.GetRoleById;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using AuthorizeAttribute = Microsoft.AspNetCore.Authorization.AuthorizeAttribute;

namespace API.Controllers
{
    [Route("api/[controller]")]

    public class RolesController : BaseApiController
    {
        private readonly IMediator _mediator;
        public RolesController(IMediator mediator) => _mediator = mediator;

        [HttpPost]
        [Authorize(Policy = "CREATE_ROLE")]
        public async Task<IActionResult> CreateRole(
            [FromBody] CreateRoleRequest request,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new CreateRoleCommand(request.RoleName, request.PermissionIds), cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{id:int}")]
        [Authorize(Policy = "UPDATE_ROLE")]
        public async Task<IActionResult> UpdateRole(
            int id,
            [FromBody] UpdateRoleRequest request,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new UpdateRoleCommand(id, request.RoleName, request.PermissionIds), cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{id:int}/deactivate")]
        [Authorize(Policy = "DEACTIVATE_ROLE")]
        public async Task<IActionResult> DeactivateRole(
            int id,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new DeactivateRoleCommand(id), cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{id:int}/reactivate")]
        [Authorize(Policy = "REACTIVATE_ROLE")]
        public async Task<IActionResult> ReactivateRole(
            int id,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new ReactivateRoleCommand(id), cancellationToken);
            return HandleResult(result);
        }


        [HttpGet]
        [Authorize(Policy = "GET_ALL_ROLES")]
        public async Task<IActionResult> GetAllRoles(
            [FromQuery] bool? isActive,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetRolesQuery(isActive), cancellationToken);
            return HandleResult(result);
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "GET_ROLE_BY_ID")]
        public async Task<IActionResult> GetRoleById(
            int id,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetRoleByIdQuery(id), cancellationToken);
            return HandleResult(result);
        }

        [HttpGet("permissions-tree")]
        [Authorize(Policy = "GET_PERMISSION_TREE")]
        public async Task<IActionResult> GetPermissionTree(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetPermissionTreeQuery(), cancellationToken);
            return HandleResult(result);
        }
    }

}