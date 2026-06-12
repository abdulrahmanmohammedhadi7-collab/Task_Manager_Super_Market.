using Application.DTOs;
using Application.Interfaces.Repositories;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Permissions.Queries.GetDeactivePermissions
{
    public class GetDeactivePermissionsHandler : IRequestHandler<GetDeactivePermissionsQuery, IReadOnlyList<PermissionDto>>
    {
        private readonly IPermissionRepository _repo;
        public GetDeactivePermissionsHandler(IPermissionRepository repo) => _repo = repo;

        public async Task<IReadOnlyList<PermissionDto>> Handle(GetDeactivePermissionsQuery request, CancellationToken cancellationToken)
        {
            var permissions = await _repo.GetByStatusWithGroupsAsync(false);

            return permissions.Select(p => new PermissionDto
            {
                PermissionId = p.PermissionId,
                PermissionCode = p.PermissionCode,
                GroupName = p.Group?.GroupName ?? "غير محدد",
                IsActive = p.IsActive
            }).ToList();
        }
    }
}
