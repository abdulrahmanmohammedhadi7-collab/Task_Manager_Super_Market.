using Application.DTOs;
using MediatR;
namespace Application.Features.Roles.Queries.GetRoleById;

public record GetRoleByIdQuery(int RoleId) : IRequest<RoleDetalisDto>;