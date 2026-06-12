using Domain.Entities;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Application.Interfaces.Repositories
{
    public interface IPermissionGroupRepository : IGenericRepository<PermissionGroup>
    {
        Task<bool> IsGroupNameUniqueAsync(string groupName, int? excludeGroupId = null);

        Task<IReadOnlyList<PermissionGroup>> GetGroupsAsync(bool? isActive = null);
    }
}