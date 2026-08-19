using Application.Common.Models;
using MediatR;
namespace Application.Features.Users.Commands.UpdateUser;

public sealed record UpdateUserCommand(int UserIdToUpdate, string Username) : IRequest<Result<bool>>;