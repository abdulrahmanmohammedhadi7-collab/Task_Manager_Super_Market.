using Application.DTOs;
using Application.Interfaces.Repositories;
using MediatR;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Features.Permissions.Queries.GetPermissionsByGroupId
{
    public class GetPermissionsByGroupIdHandler : IRequestHandler<GetPermissionsByGroupIdQuery, IReadOnlyList<PermissionsByGroupIdDto>>
    {
        private readonly IPermissionRepository _repo;

        public GetPermissionsByGroupIdHandler(IPermissionRepository repo)
        {
            _repo = repo;
        }

        public async Task<IReadOnlyList<PermissionsByGroupIdDto>> Handle(GetPermissionsByGroupIdQuery request, CancellationToken cancellationToken)
        {
            var permissions = await _repo.GetPermissionsByGroupIdAsync(request.GroupId);

            return permissions.Select(p => new PermissionsByGroupIdDto
            {
                PermissionId = p.PermissionId,
                PermissionCode = p.PermissionCode,
                IsActive = p.IsActive
            }).ToList();
        }
    }
}