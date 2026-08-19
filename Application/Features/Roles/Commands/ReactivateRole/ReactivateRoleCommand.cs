using Application.Common.Models;
using MediatR;

namespace Application.Features.Roles.Commands.ReactivateRole;
public sealed record ReactivateRoleCommand(int RoleId) : IRequest<Result<bool>>;