using Application.Common.Models;
using MediatR;
namespace Application.Features.Users.Commands.ReactivateUser;
public sealed record ReactivateUserCommand(int UserIdToReactivate) : IRequest<Result<bool>>;