using MediatR;
namespace Application.Features.Users.Commands.UpdateUser;

public record UpdateUserCommand(int UserIdToUpdate, string Username) : IRequest<bool>;