using Application.DTOs;
using MediatR;
namespace Application.Features.Users.Commands.RevokeUserRoles
{
    public record RevokeUserRoleCommand(int UserId, int RoleId) : IRequest<ActionResponse>;
}