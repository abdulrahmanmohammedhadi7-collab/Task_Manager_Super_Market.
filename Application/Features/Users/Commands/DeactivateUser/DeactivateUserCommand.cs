using Application.Common.Models;
using MediatR;

namespace Application.Features.Users.Commands.DeactivateUser;
public sealed record DeactivateUserCommand(int UserId) : IRequest<Result<bool>>;