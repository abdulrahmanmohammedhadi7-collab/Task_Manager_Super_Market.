using Application.Common.Models;
using MediatR;
namespace Application.Features.Roles.Commands.DeactivateRole;
public sealed record DeactivateRoleCommand(int RoleId) : IRequest<Result<bool>>;