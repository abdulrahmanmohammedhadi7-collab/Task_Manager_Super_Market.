using MediatR;
namespace Application.Features.PermissionGroups.Commands.UpdateGroup;
public record UpdateGroupCommand(int GroupId, string GroupName, int DisplayOrder) : IRequest<bool>;