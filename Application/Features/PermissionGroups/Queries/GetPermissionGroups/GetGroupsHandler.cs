using Application.DTOs;
using Application.Features.PermissionGroups.Queries.GetPermissionGroups;
using Application.Interfaces.Repositories;
using MediatR;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Features.PermissionGroups.Queries.GetPermissionGroups
{
    public class GetGroupsHandler : IRequestHandler<GetGroupsQuery, IReadOnlyList<PermissionGroupDto>>
    {
        private readonly IPermissionGroupRepository _repo;
        public GetGroupsHandler(IPermissionGroupRepository repo) => _repo = repo;

        public async Task<IReadOnlyList<PermissionGroupDto>> Handle(GetGroupsQuery request, CancellationToken cancellationToken)
        {
            var groups = await _repo.GetGroupsAsync(request.IsActive);

            return groups.Select(g => new PermissionGroupDto
            {
                GroupId = g.GroupId,
                GroupName = g.GroupName,
                DisplayOrder = g.DisplayOrder,
                IsActive = g.IsActive
            }).ToList();
        }
    }
}