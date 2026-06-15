using Application.DTOs;
using MediatR;
namespace Application.Features.PermissionGroups.Commands.ReactivateGroup
{

    public record ReactivateGroupCommand(int GroupId) : IRequest<ActionResponse>;
}