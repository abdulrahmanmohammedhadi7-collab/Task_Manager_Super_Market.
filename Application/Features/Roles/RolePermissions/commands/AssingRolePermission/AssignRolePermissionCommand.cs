using Application.Common.Models;
using MediatR;
namespace Application.Features.Roles.RolePermissions.commands.AssingRolePermission;
public sealed record AssignRolePermissionCommand(int RoleId, int PermissionId) : IRequest<Result<bool>>;
