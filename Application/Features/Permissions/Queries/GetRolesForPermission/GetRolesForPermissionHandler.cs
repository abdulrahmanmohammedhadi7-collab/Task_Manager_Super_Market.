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

namespace Application.Features.Permissions.Queries.GetRolesForPermission
{
    public class GetRolesForPermissionHandler : IRequestHandler<GetRolesForPermissionQuery, IReadOnlyList<RoleSummaryDto>>
    {
        private readonly IRolePermissionRepository _rolePermissionRepo;
        private readonly IPermissionRepository _permissionRepo;

        public GetRolesForPermissionHandler(IRolePermissionRepository rolePermissionRepo, IPermissionRepository permissionRepo)
        { _rolePermissionRepo = rolePermissionRepo; _permissionRepo = permissionRepo; }

        public async Task<IReadOnlyList<RoleSummaryDto>> Handle(GetRolesForPermissionQuery request, CancellationToken cancellationToken)
        {
            var permission = await _permissionRepo.GetByIdAsync(request.PermissionId);

            if (permission == null)
                throw new NotFoundException(nameof(Permission), request.PermissionId);

            return await _rolePermissionRepo.GetRolesForPermissionDtoAsync(request.PermissionId);
        }
    }
}
