using Application.DTOs;
using MediatR;
namespace Application.Features.Roles.Commands.DeactivateRole;
public record DeactivateRoleCommand(int RoleId) : IRequest<ActionResponse>;