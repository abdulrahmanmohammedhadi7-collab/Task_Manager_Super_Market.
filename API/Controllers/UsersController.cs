
using API.Requests.changePasswordRequest;
using API.Requests.CreateUserRequest;
using API.Requests.LoginRequest;
using API.Requests.Users;
using Application.Features.Users.Commands.AssignUserRole;
using Application.Features.Users.Commands.ChangePassword;
using Application.Features.Users.Commands.CreateUser;
using Application.Features.Users.Commands.DeactivateUser;
using Application.Features.Users.Commands.ReactivateUser;
using Application.Features.Users.Commands.RevokeUserRoles;
using Application.Features.Users.Commands.UpdateUser;
using Application.Features.Users.Commands.UserLogin;
using Application.Features.Users.Queries.GetAllUser;
using Application.Features.Users.Queries.GetRolesForUser;
using Application.Features.Users.Queries.GetUserDetailes;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using AuthorizeAttribute = Microsoft.AspNetCore.Authorization.AuthorizeAttribute;

namespace API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class UsersController : ControllerBase
    {
        private readonly IMediator _mediator;

        public UsersController(IMediator mediator)
        {
            _mediator = mediator;
        }

       // [AllowAnonymous]
        [HttpPost()]
        [Authorize(Policy = "CREATE_USER")]
        public async Task<IActionResult> CreateUser([FromBody] CreateUserRequest request)
        {
          
            var command = new CreateUserCommand(request.Username, request.Password);

            var userId = await _mediator.Send(command);

            return Ok(new
            {
                Success = true,
                UserId = userId,
                Message = "تم إنشاء المستخدم بنجاح"
            });
        }
        [AllowAnonymous]
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            var command = new LoginCommand(request.Username, request.Password);
            var response = await _mediator.Send(command);

            return Ok(new { Success = true, Data = response });
        }


       
        [HttpPut("change-password")]
        [Authorize(Policy = "CHANGE_PASSWORD")]

        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
        {
            var command = new ChangePasswordCommand(request.OldPassword, request.NewPassword);

            await _mediator.Send(command);

            return Ok(new { Success = true, Message = "تم تغيير كلمة المرور بنجاح." });
        }

     
        [HttpPut("{id}/deactivate")]
        [Authorize(Policy = "DEACTIVATE_USER")]
        public async Task<IActionResult> DeactivateUser(int id)
        {
            var command = new DeactivateUserCommand(id);
            await _mediator.Send(command);

            return Ok(new { Success = true, Message = "تم إيقاف المستخدم بنجاح." });
        }


     
        [HttpPut("{id}")]
        [Authorize(Policy = "UPDATE_USER")]
        public async Task<IActionResult> UpdateUser(int id, [FromBody] UpdateUserRequest request)
        {
            var command = new UpdateUserCommand(id, request.Username);
            var result = await _mediator.Send(command);
            return Ok(new
            {
                Success = true,
                Message = "تم تعديل المستخدم بنجاح",
                Data = result
            });
        }

        [HttpPut("{id}/reactivate")]
        [Authorize(Policy = "REACTIVATE_USER")] 
        public async Task<IActionResult> ReactivateUser(int id)
        {
            var command = new ReactivateUserCommand(id);
            var result = await _mediator.Send(command);
            return Ok(new
            {
                Success = true,
                Message = "تم تفعيل المستخدم بنجاح",
                Data = result
            });
        }

        [Authorize(Policy = "ASSIGN_ROLE")]
        [HttpPost("{userId}/roles/{roleId}")]
        public async Task<IActionResult> AssignRole(int userId, int roleId)
        {
            var command = new AssignUserRoleCommand(userId, roleId);
            await _mediator.Send(command);
            return Ok(new { Success = true, Message = "تم تعيين الدور للمستخدم بنجاح." });
        }

        [Authorize(Policy = "REVOKE_ROLE")]
        [HttpDelete("{userId}/roles/{roleId}")]
        public async Task<IActionResult> RevokeRole(int userId, int roleId)
        {
            var command = new RevokeUserRoleCommand(userId, roleId);
            await _mediator.Send(command);
            return Ok(new { Success = true, Message = "تم سحب الدور من المستخدم بنجاح." });
        }


        [HttpGet()]
        [Authorize(Policy = "GET_ALL_USERS")]
        public async Task<IActionResult> GetAllUsers()
        {
            var query = new GetAllUserQuery();
            var users = await _mediator.Send(query);

            return Ok(new { Success = true, Data = users });
        }
       

        [HttpGet("{id}")]
        [Authorize(Policy = "GET_USER_BY_ID")]
        public async Task<IActionResult> GetUserById(int id)
        {
            var query = new GetUserByIdQuery(id);
            var userDetails = await _mediator.Send(query);

            return Ok(new { Success = true, Data = userDetails });
        }

        [Authorize(Policy = "GET_ROLES_FOR_USER")]
        [HttpGet("{userId}/roles")]
        public async Task<IActionResult> GetRolesForUser(int userId)
        {
            var query = new GetRolesForUserQuery(userId);
            var roles = await _mediator.Send(query);
            return Ok(new { Success = true, Data = roles });
        }

    }


}
