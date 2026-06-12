using MediatR;

namespace Application.Features.Users.Commands.CreateUser;
public sealed record CreateUserCommand(string Username, string Password) : IRequest<int>;