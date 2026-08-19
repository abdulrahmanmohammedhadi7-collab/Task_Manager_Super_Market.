using Application.Common.Models;
using MediatR;
namespace Application.Features.Roles.RolePermissions.commands.RevokeRolePermission;

public sealed record RevokeRolePermissionCommand(int RoleId, int PermissionId) : IRequest<Result<bool>>;