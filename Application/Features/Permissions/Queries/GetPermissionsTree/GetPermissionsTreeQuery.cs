using Application.DTOs;
using MediatR;


namespace Application.Features.Permissions.Queries.GetPermissionsTree
{
    public sealed record GetPermissionsTreeQuery() : IRequest<IReadOnlyList<PermissionGroupWithPermissionsDto>>;


}
