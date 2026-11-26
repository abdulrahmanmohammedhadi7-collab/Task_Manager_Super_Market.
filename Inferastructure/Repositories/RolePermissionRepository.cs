using Application.DTOs;
using Application.Interfaces.Persistence;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Inferastructure.Repositories;

public class RolePermissionRepository : GenericRepository<RolePermission>, IRolePermissionRepository
{
    public RolePermissionRepository(AppDbContext dbContext) : base(dbContext)
    {
    }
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


}