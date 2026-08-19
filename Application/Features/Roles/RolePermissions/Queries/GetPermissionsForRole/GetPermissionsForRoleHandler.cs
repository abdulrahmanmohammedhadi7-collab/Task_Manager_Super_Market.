using Application.Common.Models;
using Application.DTOs;
using Application.Exceptions;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;

namespace Application.Features.Roles.RolePermissions.Queries.GetPermissionsForRole
{

    public class GetPermissionsForRoleHandler : IRequestHandler<GetPermissionsForRoleQuery, IReadOnlyList<PermissionItemDto>>
    {
        private readonly IRolePermissionRepository _rolePermissionRepo;
        private readonly IGenericRepository<Role> _roleRepo;

        public GetPermissionsForRoleHandler(IRolePermissionRepository rolePermissionRepo, IGenericRepository<Role> roleRepo)
        { _rolePermissionRepo = rolePermissionRepo; _roleRepo = roleRepo; }

        public async Task<IReadOnlyList<PermissionItemDto>> Handle(GetPermissionsForRoleQuery request, CancellationToken cancellationToken)
        {
            return await _rolePermissionRepo.GetAllAsync(
                selector: rp => new PermissionItemDto
                {
                    PermissionId = rp.PermissionId,
                    PermissionCode = rp.Permission.PermissionCode,
                    Description = rp.Permission.Description
                }
                 , predicate: u => u.RoleId == request.RoleId && u.IsActive == true && u.Permission.IsActive == true);
        }
    }
}
