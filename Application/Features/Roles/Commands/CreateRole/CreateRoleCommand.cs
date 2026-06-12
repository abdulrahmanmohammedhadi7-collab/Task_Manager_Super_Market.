using MediatR;

namespace Application.Features.Roles.Commands.CreateRole
{
    public record CreateRoleCommand(string RoleName) : IRequest<int>;
}