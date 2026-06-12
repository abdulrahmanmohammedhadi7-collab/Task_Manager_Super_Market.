using MediatR;
namespace Application.Features.Permissions.Commands.CreatePermission;
public record CreatePermissionCommand(string PermissionCode, int GroupId, string? Description) : IRequest<int>;