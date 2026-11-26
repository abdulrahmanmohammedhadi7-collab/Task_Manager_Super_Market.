using Application.Common.Models;
using MediatR;

namespace Application.Features.Roles.Commands.CreateRole
{
    public sealed record CreateRoleCommand(
        string RoleName,
        IReadOnlyList<int> PermissionIds
    ) : IRequest<Result<int>>;
}