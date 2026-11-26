using Application.Common.Models;
using Application.DTOs.Users_Roles_Permissions;
using MediatR;

namespace Application.Features.Roles.Queries.GetPermissionTree
{
    public sealed record GetPermissionTreeQuery() : IRequest<Result<IReadOnlyList<PermissionGroupTreeDto>>>;
}
