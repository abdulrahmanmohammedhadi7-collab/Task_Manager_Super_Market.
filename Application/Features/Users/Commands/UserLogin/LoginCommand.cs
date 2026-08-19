using Application.Common.Models;
using MediatR;
namespace Application.Features.Users.Commands.UserLogin
{
    public sealed record LoginCommand(string Username, string Password) : IRequest<Result<LoginResponse>>;
}