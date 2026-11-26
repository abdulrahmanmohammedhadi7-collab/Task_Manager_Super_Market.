using Application.Common.Models;
using Application.DTOs.Users_Roles;
using MediatR;
namespace Application.Features.Roles.Queries.GetAllRoles;

public sealed record GetRolesQuery(bool? IsActive = null): IRequest<Result<IReadOnlyList<RoleListItemDto>>>;