using Application.DTOs;
using MediatR;
namespace Application.Features.PermissionGroups.Queries.GetDetails;
public record GetPermissionGroupDetailsQuery(int GroupId) : IRequest<PermissionGroupDetalisDto>;