using Application.DTOs;
using MediatR;
namespace Application.Features.PermissionGroups.Commands.DeactivateGroup;
public record DeactivateGroupCommand(int GroupId) : IRequest<ActionResponse>;