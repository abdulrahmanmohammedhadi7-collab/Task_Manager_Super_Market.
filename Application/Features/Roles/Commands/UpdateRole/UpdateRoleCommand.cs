using MediatR;

namespace Application.Features.Roles.Commands.UpdateRole
{
    public record UpdateRoleCommand(int RoleId, string RoleName) : IRequest<bool>;
}