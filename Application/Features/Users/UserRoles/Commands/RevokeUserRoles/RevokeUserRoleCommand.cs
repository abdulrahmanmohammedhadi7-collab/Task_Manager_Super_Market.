using Application.Common.Models;
using MediatR;

namespace Application.Features.Users.UserRoles.Commands.RevokeUserRoles
{
    public sealed record RevokeUserRoleCommand(int UserId, int RoleId) : IRequest<Result<bool>>;
}