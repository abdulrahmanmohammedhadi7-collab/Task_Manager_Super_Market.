using Application.DTOs;
using MediatR;
namespace Application.Features.Permissions.Queries.GetDeactivePermissions;
public record GetDeactivePermissionsQuery() : IRequest<IReadOnlyList<PermissionDto>>;