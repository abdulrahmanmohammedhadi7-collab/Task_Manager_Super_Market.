using Application.DTOs;
using MediatR;
namespace Application.Features.Roles.Commands.ReactivateRole;
public record ReactivateRoleCommand(int RoleId) : IRequest<ActionResponse>;