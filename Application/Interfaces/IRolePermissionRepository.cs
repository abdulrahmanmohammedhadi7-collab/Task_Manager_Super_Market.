using Application.DTOs;
using Domain.Entities;

namespace Application.Interfaces;

public interface IRolePermissionRepository : IGenericRepository<RolePermission>
{
    Task<bool> IsPermissionInUseAsync(int permissionId);
    Task<List<string>> GetPermissionCodesForUserAsync(int userId);
    Task<RolePermission?> GetRolePermissionAsync(int roleId, int permissionId);
    Task<IReadOnlyList<PermissionSummaryDto>> GetPermissionsForRoleDtoAsync(int roleId);
    Task<IReadOnlyList<RoleSummaryDto>> GetRolesForPermissionDtoAsync(int permissionId);
}