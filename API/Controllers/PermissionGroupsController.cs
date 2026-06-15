using API._ٌRequests;
using Application.Features.PermissionGroups.Commands.CreateGroups;
using Application.Features.PermissionGroups.Commands.DeactivateGroup;
using Application.Features.PermissionGroups.Commands.ReactivateGroup;
using Application.Features.PermissionGroups.Commands.UpdateGroup;
using Application.Features.PermissionGroups.Queries.GetDetails;
using Application.Features.PermissionGroups.Queries.GetPermissionGroups;
using Application.Features.Permissions.Queries.GetPermissionsByGroupId;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;


namespace API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class PermissionGroupsController : ControllerBase
    {
        private readonly IMediator _mediator;
        public PermissionGroupsController(IMediator mediator) => _mediator = mediator;

     
        [HttpPost]
        [Authorize(Policy = "CREATE_PERMISSION_GROUP")]
        public async Task<IActionResult> Create([FromBody] CreateGroupRequest request)
        {
            var result = await _mediator.Send(new CreateGroupCommand(request.GroupName, request.DisplayOrder));
            return Ok(new { Success = true, Data = result, Message = "تم إنشاء المجموعة بنجاح." });
        }

        [HttpPut("{id}")]
        [Authorize(Policy = "UPDATE_PERMISSION_GROUP")]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateGroupRequest request)
        {
            var result = await _mediator.Send(new UpdateGroupCommand(id, request.GroupName, request.DisplayOrder));
            return Ok(new { Success = true, Data = result, Message = "تم تعديل المجموعة بنجاح." });
        }

        [HttpPut("{id}/deactivate")]    
        [Authorize(Policy = "DEACTIVATE_PERMISSION_GROUP")]
        public async Task<IActionResult> Deactivate(int id)
        {
            var result = await _mediator.Send(new DeactivateGroupCommand(id));
            return Ok(new { result.Success, result.Message });
        }

        [HttpPut("{id}/reactivate")]
        [Authorize(Policy = "REACTIVATE_PERMISSION_GROUP")]
        public async Task<IActionResult> Reactivate(int id)
        {
            var command = new ReactivateGroupCommand(id);
            var result = await _mediator.Send(command);

            return Ok(new { result.Success, result.Message });
        }

        [HttpGet]
        [Authorize(Policy = "VIEW_PERMISSION_GROUPS")]
        public async Task<IActionResult> GetGroups([FromQuery] bool? isActive)
        {
            var query = new GetGroupsQuery(isActive);
            var result = await _mediator.Send(query);

            return Ok(new { Success = true, Data = result, Message = "تم جلب المجموعات بنجاح." });
        }

        [HttpGet("{id}")]
        [Authorize(Policy = "GET_PERMISSION_GROUP_DETAILS")]
        public async Task<IActionResult> GetGroupDetails(int id)
        {
            var query = new GetPermissionGroupDetailsQuery(id);

            var result = await _mediator.Send(query);

            return Ok(new { Success = true, Data = result });
        }


        [HttpGet("group/{groupId}")]
        [Authorize(Policy = "GET_PERMISSIONS_FOR_GROUP")]
        public async Task<IActionResult> GetPermissionsForGroup(int groupId)
        {
            var query = new GetPermissionsByGroupIdQuery(groupId);
            var result = await _mediator.Send(query);

            return Ok(new { Success = true, Data = result, Message = "تم جلب الصلاحيات التابعة للمجموعة بنجاح." });
        }
    }
}