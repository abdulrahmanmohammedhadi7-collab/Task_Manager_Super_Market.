using Application.DTOs;
using MediatR;
namespace Application.Features.Permissions.Commands.DeactivatePermission;
public record DeactivatePermissionCommand(int PermissionId) : IRequest<ActionResponse>;