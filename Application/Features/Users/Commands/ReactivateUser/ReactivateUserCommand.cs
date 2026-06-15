using Application.DTOs;
using MediatR;
namespace Application.Features.Users.Commands.ReactivateUser;
public record ReactivateUserCommand(int UserIdToReactivate) : IRequest<ActionResponse>;