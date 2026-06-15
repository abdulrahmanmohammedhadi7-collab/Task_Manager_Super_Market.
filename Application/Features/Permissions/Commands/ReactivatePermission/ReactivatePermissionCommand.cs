using Application.DTOs;
using MediatR;
namespace Application.Features.Permissions.Commands.ReactivatePermission;
public record ReactivatePermissionCommand(int PermissionId) : IRequest<ActionResponse>;