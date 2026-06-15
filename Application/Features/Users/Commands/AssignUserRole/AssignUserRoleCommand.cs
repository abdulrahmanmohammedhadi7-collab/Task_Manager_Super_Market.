using Application.DTOs;
using MediatR;

namespace Application.Features.Users.Commands.AssignUserRole
{
    public record AssignUserRoleCommand(int UserId, int RoleId) : IRequest<ActionResponse>;
}