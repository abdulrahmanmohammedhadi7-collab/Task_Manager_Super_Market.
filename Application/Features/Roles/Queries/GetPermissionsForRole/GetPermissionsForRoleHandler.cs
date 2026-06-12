using Application.DTOs;
using Application.Exceptions;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Roles.Queries.GetPermissionsForRole
{

    public class GetPermissionsForRoleHandler : IRequestHandler<GetPermissionsForRoleQuery, IReadOnlyList<PermissionSummaryDto>>
    {
        private readonly IRolePermissionRepository _rolePermissionRepo;
        private readonly IRoleRepository _roleRepo;

        public GetPermissionsForRoleHandler(IRolePermissionRepository rolePermissionRepo, IRoleRepository roleRepo)
        { _rolePermissionRepo = rolePermissionRepo; _roleRepo = roleRepo; }

        public async Task<IReadOnlyList<PermissionSummaryDto>> Handle(GetPermissionsForRoleQuery request, CancellationToken cancellationToken)
        {
            if (!await _roleRepo.AnyAsync(c => c.RoleId == request.RoleId && c.IsActive))
                throw new NotFoundException(nameof(Role), request.RoleId);

            return await _rolePermissionRepo.GetPermissionsForRoleDtoAsync(request.RoleId);
        }
    }
}
