using API.Requests;
using API.Requests.changePasswordRequest;
using API.Requests.CreateUserRequest;
using API.Requests.LoginRequest;
using API.Requests.Users;
using Application.Features.Users.Commands.ChangePassword;
using Application.Features.Users.Commands.CreateUser;
using Application.Features.Users.Commands.DeactivateUser;
using Application.Features.Users.Commands.ReactivateUser;
using Application.Features.Users.Commands.ResetPassword;
using Application.Features.Users.Commands.UpdateUser;
using Application.Features.Users.Commands.UserLogin;
using Application.Features.Users.Queries.GetAllUser;
using Application.Features.Users.Queries.GetUserDetailes;
using Application.Features.Users.UserRoles.Commands.AssignUserRole;
using Application.Features.Users.UserRoles.Commands.RevokeUserRoles;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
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
        [HttpPost]
        [Authorize(Policy = "CREATE_USER")]
        public async Task<IActionResult> CreateUser([FromBody] CreateUserRequest request)
        {
          
            var result = await _mediator.Send(new CreateUserCommand(request.Username, request.Password));

            if (!result.IsSuccess)
            {
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            }


            return StatusCode(result.StatusCode, new { Success = true, Data = result.Data, Message = result.Message });

        }


        [HttpPut("{id}")]
        [Authorize(Policy = "UPDATE_USER")]
        public async Task<IActionResult> UpdateUser(int id, [FromBody] UpdateUserRequest request)
        {
            var result = await _mediator.Send(new UpdateUserCommand(id, request.Username));

            if (!result.IsSuccess)
            {
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            }


            return StatusCode(result.StatusCode, new { Success = true, Message = result.Message });

        }

        [AllowAnonymous]
        [HttpPost("login")]
        [EnableRateLimiting("LoginPolicy")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            var result = await _mediator.Send(new LoginCommand(request.Username, request.Password));

            if (!result.IsSuccess)
            {
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            }


            return StatusCode(result.StatusCode, new { Success = true, Data = result.Data ,Message = result.Message });

        }


       
        [HttpPut("change-password")]
        [Authorize(Policy = "CHANGE_PASSWORD")]

        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
        {

         var result =  await _mediator.Send(new ChangePasswordCommand(request.OldPassword, request.NewPassword));

            if (!result.IsSuccess)
            {
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            }


            return StatusCode(result.StatusCode, new { Success = true, Message = result.Message });
        }

     
        [HttpPut("{id}/deactivate")]
        [Authorize(Policy = "DEACTIVATE_USER")]
        public async Task<IActionResult> DeactivateUser(int id)
        {

            var result = await _mediator.Send(new DeactivateUserCommand(id));

            if (!result.IsSuccess)
            {
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            }

            return StatusCode(result.StatusCode, new { Success = true, Message = result.Message });
        }


     
        [HttpPut("{id}/reactivate")]
        [Authorize(Policy = "REACTIVATE_USER")] 
        public async Task<IActionResult> ReactivateUser(int id)
        {
            var result = await _mediator.Send(new ReactivateUserCommand(id));

            if (!result.IsSuccess)
            {
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            }

            return StatusCode(result.StatusCode, new { Success = true, Message = result.Message });
        }

        [Authorize(Policy = "ASSIGN_ROLE")]
        [HttpPost("{userId}/roles/{roleId}")]
        public async Task<IActionResult> AssignRole(int userId, int roleId)
        {
            var result = await _mediator.Send(new AssignUserRoleCommand(userId, roleId));

            if (!result.IsSuccess)
            {
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            }

            return StatusCode(result.StatusCode, new { Success = true, Message = result.Message });
        }

        [Authorize(Policy = "REVOKE_ROLE")]
        [HttpPut("{userId}/roles/{roleId}")]
        public async Task<IActionResult> RevokeRole(int userId, int roleId)
        {
            var result = await _mediator.Send(new RevokeUserRoleCommand(userId, roleId));

            if (!result.IsSuccess)
            {
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            }

            return StatusCode(result.StatusCode, new { Success = true, Message = result.Message });

        }

        [Authorize(Policy = "RESET_USER_PASSWORD")]
        [HttpPut("{id}/reset-password")]
        public async Task<IActionResult> ResetPassword(int id, [FromBody] ResetPasswordRequest request)
        {
            var result = await _mediator.Send(new ResetPasswordCommand(id, request.NewPassword));

            if (!result.IsSuccess)
            {
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            }

            return Ok(new { Success = true, Message = result.Message });
        }


        [HttpGet]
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

       

    }


}
