using MediatR;
namespace Application.Features.Users.Commands.UserLogin
{
    public record LoginCommand(string Username, string Password) : IRequest<LoginResponse>;
}