using Application.Common.Models;
using Application.DTOs;
using MediatR;
namespace Application.Features.Roles.Queries.GetRoleById;

public sealed record GetRoleByIdQuery(int RoleId) : IRequest<Result<RoleDetalisDto>>;