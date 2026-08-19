using Application.Common.Models;
using MediatR;

namespace Application.Features.Roles.Commands.UpdateRole
{
    public sealed record UpdateRoleCommand(int RoleId, string RoleName) : IRequest<Result<bool>>;
}