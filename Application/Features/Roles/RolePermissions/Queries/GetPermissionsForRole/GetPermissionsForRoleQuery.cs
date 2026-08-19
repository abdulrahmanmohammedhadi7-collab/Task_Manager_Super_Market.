using Application.DTOs;
using MediatR;


namespace Application.Features.Roles.RolePermissions.Queries.GetPermissionsForRole
{
    public sealed record GetPermissionsForRoleQuery(int RoleId) : IRequest<IReadOnlyList<PermissionItemDto>>;
}
