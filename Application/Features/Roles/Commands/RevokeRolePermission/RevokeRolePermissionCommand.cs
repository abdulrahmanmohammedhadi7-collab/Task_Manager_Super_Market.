using Application.DTOs;
using MediatR;
namespace Application.Features.Roles.Commands.RevokeRolePermission;
public record RevokeRolePermissionCommand(int RoleId, int PermissionId) : IRequest<ActionResponse>;