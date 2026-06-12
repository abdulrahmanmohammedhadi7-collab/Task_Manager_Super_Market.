using API._ٌRequests;
using Application.Features.Permissions.Commands.CreatePermission;
using Application.Features.Permissions.Commands.DeactivatePermission;
using Application.Features.Permissions.Commands.ReactivatePermission;
using Application.Features.Permissions.Commands.UpdatePermission;
using Application.Features.Permissions.Queries.GetActivePermissions;
using Application.Features.Permissions.Queries.GetDeactivePermissions;
using Application.Features.Permissions.Queries.GetPermissionById;
using Application.Features.Permissions.Queries.GetPermissionsByGroupId;
using Application.Features.Permissions.Queries.GetRolesForPermission;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class PermissionsController : ControllerBase
    {
        private readonly IMediator _mediator;
        public PermissionsController(IMediator mediator) => _mediator = mediator;

        [HttpPost]
        [Authorize(Policy = "CREATE_PERMISSION")]

        public async Task<IActionResult> Create([FromBody] CreatePermissionRequest request)
        {
            var result = await _mediator.Send(new CreatePermissionCommand(request.PermissionCode, request.GroupId, request.Description));
            return Ok(new { Success = true, Data = result, Message = "تم إنشاء الصلاحية بنجاح." });
        }

        [HttpPut("{id}")]
        [Authorize(Policy = "UPDATE_PERMISSION")]

        public async Task<IActionResult> Update(int id, [FromBody] UpdatePermissionRequest request)
        {

            var result = await _mediator.Send(new UpdatePermissionCommand(
            id,
            request.PermissionCode,
            request.GroupId,
            request.Description));

            return Ok(new { Success = true, Data = result, Message = "تم تعديل الصلاحية بنجاح." });
        }


        [HttpDelete("{id}")]
        [Authorize(Policy = "DEACTIVATE_PERMISSION")]

        public async Task<IActionResult> Deactivate(int id)
        {
            var result = await _mediator.Send(new DeactivatePermissionCommand(id));
            return Ok(new { Success = true, Data = result, Message = "تم إيقاف الصلاحية بنجاح." });
        }

        [HttpPut("{id}/reactivate")]
        [Authorize(Policy = "REACTIVATE_PERMISSION")]

        public async Task<IActionResult> Reactivate(int id)
        {
            var result = await _mediator.Send(new ReactivatePermissionCommand(id));
            return Ok(new { Success = true, Data = result, Message = "تم إعادة تفعيل الصلاحية بنجاح." });
        }


        [HttpGet("active")]
        [Authorize(Policy = "GET_ACTIVE_PERMISSIONS")]

        public async Task<IActionResult> GetActivePermission()
        {
            var result = await _mediator.Send(new GetActivePermissionsQuery());
            return Ok(new { Success = true, Data = result, Message = "تم جلب الصلاحيات بنجاح." });
        }


        [HttpGet("deactive")]
        [Authorize(Policy = "GET_DEACTIVATED_PERMISSIONS")]

        public async Task<IActionResult> GetDeactivePermission()
        {
            var result = await _mediator.Send(new GetDeactivePermissionsQuery());
            return Ok(new { Success = true, Data = result, Message = "تم جلب الصلاحيات بنجاح." });
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "GET_PERMISSION_BY_ID")]
        
        public async Task<IActionResult> GetById(int id)
        {
            var result = await _mediator.Send(new GetPermissionByIdQuery(id));
            return Ok(new { Success = true, Data = result, Message = "تم جلب تفاصيل الصلاحية بنجاح." });
        }


        [HttpGet("group/{groupId}")]
        [Authorize(Policy = "GET_PERMISSIONS_FOR_GROUP")]
        public async Task<IActionResult> GetPermissionsForGroup(int groupId)
        {
            var query = new GetPermissionsByGroupIdQuery(groupId);
            var result = await _mediator.Send(query);

            return Ok(new { Success = true, Data = result, Message = "تم جلب الصلاحيات التابعة للمجموعة بنجاح." });
        }

        [HttpGet("{permissionId}/roles")] 
        [Authorize(Policy = "VIEW_ROLES_FOR_PERMISSION")] 
        public async Task<IActionResult> GetRolesForPermission(int permissionId)
        {
            var query = new GetRolesForPermissionQuery(permissionId);
            var result = await _mediator.Send(query);
            return Ok(new { Success = true, Data = result, Message = "تم جلب الأدوار المرتبطة بالصلاحية بنجاح." });
        }
    }
}