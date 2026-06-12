using Application.DTOs;
using MediatR;
namespace Application.Features.Permissions.Queries.GetPermissionById;
public record GetPermissionByIdQuery(int PermissionId) : IRequest<PermissionDetalisDto>;
