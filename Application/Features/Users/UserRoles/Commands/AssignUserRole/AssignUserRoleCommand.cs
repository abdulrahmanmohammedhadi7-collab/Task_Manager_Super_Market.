using Application.Common.Models;
using MediatR;

namespace Application.Features.Users.UserRoles.Commands.AssignUserRole
{
    public sealed record AssignUserRoleCommand(int UserId, int RoleId) : IRequest<Result<bool>>;
}