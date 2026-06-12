using Domain.Entities;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Application.Interfaces.Repositories
{
    public interface IPermissionRepository : IGenericRepository<Permission>
    {
        Task<bool> IsPermissionCodeUniqueAsync(string code, int? excludeId = null);
        Task<IReadOnlyList<Permission>> GetByStatusWithGroupsAsync(bool isActive);
        Task<bool> HasActivePermissionsInGroupAsync(int groupId);
        Task<IReadOnlyList<Permission>> GetPermissionsByGroupIdAsync(int groupId);

    }
}