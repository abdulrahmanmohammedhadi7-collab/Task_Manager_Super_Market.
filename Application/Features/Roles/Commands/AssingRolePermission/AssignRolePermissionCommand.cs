using Application.DTOs;
using MediatR;
namespace Application.Features.Roles.Commands.AssingRolePermission;
public record AssignRolePermissionCommand(int RoleId, int PermissionId) : IRequest<ActionResponse>;
