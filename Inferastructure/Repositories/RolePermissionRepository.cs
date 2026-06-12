using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Inferastructure.Repositories;

public class RolePermissionRepository : GenericRepository<RolePermission>, IRolePermissionRepository
{
    public RolePermissionRepository(AppDbContext dbContext) : base(dbContext)
    {
    }

    //used in Permission class
    public async Task<bool> IsPermissionInUseAsync(int permissionId)
    {
        return await _dbSet.AsNoTracking()
            .AnyAsync(rp =>
                rp.PermissionId == permissionId &&
                rp.IsActive == true &&
                rp.Role.IsActive == true);
    }

    //used in Login Class
    public async Task<List<string>> GetPermissionCodesForUserAsync(int userId)
    {
        // رحلة بحث ذكية من المستخدم -> إلى الدور -> إلى الصلاحية
        return await _dbContext.UserRoles
            .AsNoTracking()
            .Where(ur => ur.UserId == userId && ur.IsActive == true && ur.Role.IsActive == true)
            .Join(_dbContext.RolePermissions.Where(rp => rp.IsActive == true),
                  ur => ur.RoleId,
                  rp => rp.RoleId,
                  (ur, rp) => rp.Permission)
            .Where(p => p.IsActive == true && p.Group.IsActive == true)
            .Select(p => p.PermissionCode)
            .Distinct()
            .ToListAsync();
    }

    public async Task<RolePermission?> GetRolePermissionAsync(int roleId, int permissionId)
    {

        return await _dbContext.RolePermissions
            .FirstOrDefaultAsync(rp => rp.RoleId == roleId && rp.PermissionId == permissionId);
    }

    // used in Role Class
    public async Task<IReadOnlyList<PermissionSummaryDto>> GetPermissionsForRoleDtoAsync(int roleId)
    {
        return await _dbContext.RolePermissions
            .AsNoTracking()
            .Where(rp => rp.RoleId == roleId && rp.IsActive == true && rp.Permission.IsActive == true) 
            .Select(rp => new PermissionSummaryDto
            {
                PermissionId = rp.PermissionId,
                PermissionCode = rp.Permission.PermissionCode,
                Description = rp.Permission.Description
            })
            .ToListAsync();
    }

    // used in Permission Class
    public async Task<IReadOnlyList<RoleSummaryDto>> GetRolesForPermissionDtoAsync(int permissionId)
    {
        return await _dbContext.RolePermissions
            .AsNoTracking()
            .Where(rp => rp.PermissionId == permissionId && rp.IsActive == true && rp.Role.IsActive == true)
            .Select(rp => new RoleSummaryDto
            {
                RoleId = rp.RoleId,
                RoleName = rp.Role.RoleName
            })
            .ToListAsync();
    }
}