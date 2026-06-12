using Application.DTOs;
using MediatR;
namespace Application.Features.Permissions.Queries.GetActivePermissions;
public record GetActivePermissionsQuery() : IRequest<IReadOnlyList<PermissionDto>>;