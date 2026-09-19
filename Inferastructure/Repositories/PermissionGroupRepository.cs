using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;


namespace Inferastructure.Repositories
{
    public class PermissionGroupRepository : GenericRepository<PermissionGroup>, IPermissionGroupRepository
    {
        public PermissionGroupRepository(AppDbContext dbContext) : base(dbContext)
        {

        }
        public async Task<IReadOnlyList<PermissionGroupWithPermissionsDto>> GetGroupsWithPermissionsTreeAsync()
        {
            return await _dbSet
                .AsNoTracking()
                .Where(g => g.IsActive == true)
                .OrderBy(g => g.DisplayOrder)
                .Select(g => new PermissionGroupWithPermissionsDto
                {
                    GroupId = g.GroupId,
                    GroupName = g.GroupName,
                    Permissions = g.Permissions
                        .Where(p => p.IsActive == true)
                        .Select(p => new PermissionItemDto
                        {
                            PermissionId = p.PermissionId,
                            PermissionCode = p.PermissionCode,
                            Description = p.Description
                        }).ToArray()
                })
                .ToListAsync();
        }

    }
}
