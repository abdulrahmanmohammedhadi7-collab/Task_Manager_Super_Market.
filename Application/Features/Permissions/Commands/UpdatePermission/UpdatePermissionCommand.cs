using MediatR;
namespace Application.Features.Permissions.Commands.UpdatePermission;
public record UpdatePermissionCommand(int PermissionId, string PermissionCode, int GroupId, string? Description) : IRequest<bool>;