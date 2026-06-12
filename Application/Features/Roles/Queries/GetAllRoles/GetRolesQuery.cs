using Application.DTOs;
using MediatR;
namespace Application.Features.Roles.Queries.GetAllRoles;

public sealed record GetRolesQuery() : IRequest<IReadOnlyList<RoleDto>>;