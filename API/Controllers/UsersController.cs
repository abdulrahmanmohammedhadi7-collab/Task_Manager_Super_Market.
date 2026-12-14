using API.Requests;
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
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using AuthorizeAttribute = Microsoft.AspNetCore.Authorization.AuthorizeAttribute;

namespace API.Controllers
{
    [Route("api/[controller]")]

    public class UsersController : BaseApiController
    {
        private readonly IMediator _mediator;
        public UsersController(IMediator mediator) => _mediator = mediator;

        [AllowAnonymous]
        [HttpPost("login")]
        [EnableRateLimiting("LoginPolicy")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request,CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new LoginCommand(request.Username, request.Password), cancellationToken);
            return HandleResult(result);
        }

     
        [HttpPost]
        [Authorize(Policy = "CREATE_USER")]
        public async Task<IActionResult> CreateUser([FromBody] CreateUserRequest request,CancellationToken cancellationToken)
        {
            var command = new CreateUserCommand(request.Username, request.Password, request.RoleIds);
            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{id:int}")]
        [Authorize(Policy = "UPDATE_USER")]
        public async Task<IActionResult> UpdateUser(int id,[FromBody] UpdateUserRequest request,CancellationToken cancellationToken)
        {
            var command = new UpdateUserCommand(id, request.Username, request.RoleIds);
            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("change-password")]
        [Authorize(Policy = "CHANGE_PASSWORD")]
        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request,CancellationToken cancellationToken)
        {
            var command = new ChangePasswordCommand(request.CurrentPassword, request.NewPassword, request.ConfirmNewPassword);
            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{id:int}/reset-password")]
        [Authorize(Policy = "RESET_USER_PASSWORD")]
        public async Task<IActionResult> ResetPassword(int id,[FromBody] ResetPasswordRequest request,CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new ResetPasswordCommand(id, request.NewPassword), cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{id:int}/deactivate")]
        [Authorize(Policy = "DEACTIVATE_USER")]
        public async Task<IActionResult> DeactivateUser(int id,CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new DeactivateUserCommand(id), cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{id:int}/reactivate")]
        [Authorize(Policy = "REACTIVATE_USER")]
        public async Task<IActionResult> ReactivateUser(int id,CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new ReactivateUserCommand(id), cancellationToken);
            return HandleResult(result);
        }

        [HttpGet]
        [Authorize(Policy = "VIEW_ALL_USERS")]
        public async Task<IActionResult> GetAllUsers([FromQuery] bool? isActive,CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetUsersQuery(isActive), cancellationToken);
            return HandleResult(result);
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "VIEW_USER_BY_ID")]
        public async Task<IActionResult> GetUserById(int id,CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetUserByIdQuery(id), cancellationToken);
            return HandleResult(result);
        }
    }

}
