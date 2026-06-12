using MediatR;

namespace Application.Features.Users.Commands.DeactivateUser;
public sealed record DeactivateUserCommand(int UserIdToDeactivate) : IRequest<bool>;