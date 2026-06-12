using MediatR;
namespace Application.Features.PermissionGroups.Commands.CreateGroups;
public record CreateGroupCommand(string GroupName, int DisplayOrder) : IRequest<int>;