using Application.DTOs;
using Application.Interfaces;
using MediatR;


namespace Application.Features.Permissions.Queries.GetPermissionsTree
{
    public class GetPermissionsTreeHandler: IRequestHandler<GetPermissionsTreeQuery,IReadOnlyList<PermissionGroupWithPermissionsDto>>
    {
        private readonly IPermissionGroupRepository _groupRepo;

        public GetPermissionsTreeHandler(IPermissionGroupRepository groupRepo)
        {
            _groupRepo = groupRepo;
        }

        public async Task<IReadOnlyList<PermissionGroupWithPermissionsDto>> Handle(GetPermissionsTreeQuery request, CancellationToken ct)
        {

            return await _groupRepo.GetGroupsWithPermissionsTreeAsync();
            
        }
    }
}
