using Application.DTOs;
using Domain.Entities;


namespace Application.Interfaces
{
    public interface IPermissionGroupRepository : IGenericRepository<PermissionGroup>
    {
        Task<IReadOnlyList<PermissionGroupWithPermissionsDto>> GetGroupsWithPermissionsTreeAsync();
    }
}
