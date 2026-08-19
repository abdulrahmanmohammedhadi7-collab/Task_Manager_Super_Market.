using Application.Common.Models;
using MediatR;


namespace Application.Features.Users.Commands.ResetPassword
{
    public sealed record ResetPasswordCommand(int UserId, string NewPassword) : IRequest<Result<bool>>;
}
