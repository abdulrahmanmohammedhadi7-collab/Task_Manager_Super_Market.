using API.Requests.Roles;
using Application.Features.Roles.Commands.CreateRole;
using Application.Features.Roles.Commands.DeactivateRole;
using Application.Features.Roles.Commands.ReactivateRole;
using Application.Features.Roles.Commands.UpdateRole;
using Application.Features.Roles.Queries.GetAllRoles;
using Application.Features.Roles.Queries.GetRoleById;
using Application.Features.Roles.RolePermissions.commands.AssingRolePermission;
using Application.Features.Roles.RolePermissions.commands.RevokeRolePermission;
using Application.Features.Roles.RolePermissions.Queries.GetPermissionsForRole;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using AuthorizeAttribute = Microsoft.AspNetCore.Authorization.AuthorizeAttribute;

namespace API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]

    public class RoleController : ControllerBase
    {
        private readonly IMediator _mediator;

        public RoleController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpPost]
        [Authorize(Policy = "CREATE_ROLE")]

        public async Task<IActionResult> CreateRole([FromBody] CreateRoleRequest request)
        {
            var command = new CreateRoleCommand(request.RoleName);
            var result = await _mediator.Send(command);

            if (!result.IsSuccess)
            {
                return StatusCode(result.StatusCode, new {Success = false, Message = result.ErrorMessage});
            }
           
            return StatusCode(result.StatusCode,new {Success = true, Data = result.Data, Message = result.Message});
        }

        [HttpPut("{id}")]
        [Authorize(Policy = "UPDATE_ROLE")]

        public async Task<IActionResult> UpdateRole(int Id, [FromBody] UpdateRoleRequest request)
        {
            var command = new UpdateRoleCommand(Id, request.RoleName);
            var result = await _mediator.Send(command);

            if (!result.IsSuccess)
            {
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage});
            }
            return StatusCode(result.StatusCode, new {Success = true, Message = result.Message});

        }

        [HttpPut("{id}/deactivate")]
        [Authorize(Policy = "DEACTIVATE_ROLE")]

        public async Task<IActionResult> DeactivateRole(int id)
        {
            var command = new DeactivateRoleCommand(id);
            var result = await _mediator.Send(command);

            if (!result.IsSuccess)
            {
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage});
            }

            return StatusCode(result.StatusCode, new { Success = true, Message = result.Message});
           
        }

        [HttpPut("{id}/reactivate")]
        [Authorize(Policy = "REACTIVATE_ROLE")]

        public async Task<IActionResult> ReactivateRole(int id)
        {
            var command = new ReactivateRoleCommand(id);
            var result = await _mediator.Send(command);

            if (!result.IsSuccess)
            {
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            }

            return StatusCode(result.StatusCode, new {  Success = true, Message = result.Message});
        }

        [Authorize(Policy = "ASSIGN_ROLE_PERMISSION")]
        [HttpPost("{roleId}/permissions/{permissionId}")]
        public async Task<IActionResult> AssignPermission(int roleId, int PermissionId)
        {
            var result = await _mediator.Send(new AssignRolePermissionCommand(roleId, PermissionId));

            if (!result.IsSuccess)
            {
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            }

            return StatusCode(result.StatusCode, new { Success = true, Message = result.Message });
        }

        [Authorize(Policy = "REVOKE_ROLE_PERMISSION")]
        [HttpDelete("{roleId}/permissions/{permissionId}")]
        public async Task<IActionResult> RevokeRolePermission(int roleId, int permissionId)
        {
            var result = await _mediator.Send(new RevokeRolePermissionCommand(roleId, permissionId));

            if (!result.IsSuccess)
            {
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            }

            return StatusCode(result.StatusCode, new { Success = true, Message = result.Message });
        }

        [HttpGet]
        [Authorize(Policy = "GET_ALL_ROLES")]

        public async Task<IActionResult> GetAllRoles()
        {
            var query = new GetRolesQuery();
            var roles = await _mediator.Send(query);

            return Ok(new { Success = true, Data = roles });
        }

        [HttpGet("{id}")]
        [Authorize(Policy = "GET_ROLE_BY_ID")]

        public async Task<IActionResult> GetRoleById(int id)
        {
            var result = await _mediator.Send(new GetRoleByIdQuery(id));

            if (!result.IsSuccess)
            {
              return  StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            }

            return StatusCode(result.StatusCode, new {Success = true, Data = result.Data ,Message = result.Message });
        }

      
        [Authorize(Policy = "GET_PERMISSIONS_FOR_ROLE")]
        [HttpGet("{roleId}/permissions")]
        public async Task<IActionResult> GetPermissionsForRole(int roleId)
        {
            var result = await _mediator.Send(new GetPermissionsForRoleQuery(roleId));
            return Ok(new { Success = true, Data = result, Message = "تم جلب الصلاحيات التابعة للدور بنجاح." });
        }

    }
}
