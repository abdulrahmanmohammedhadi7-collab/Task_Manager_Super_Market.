using Application.Interfaces.Repositories;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Inferastructure.Repositories
{
    public class PermissionRepository : GenericRepository<Permission>, IPermissionRepository
    {
        public PermissionRepository(AppDbContext dbContext) : base(dbContext) { }

        public async Task<IReadOnlyList<Permission>> GetByStatusWithGroupsAsync(bool isActive)
        {

            return await _dbContext.Permissions
                .AsNoTracking()
                .Include(p => p.Group)
                .Where(p => p.IsActive == isActive)
                .ToListAsync();
        }

        public async Task<IReadOnlyList<Permission>> GetPermissionsByGroupIdAsync(int groupId)
        {
               return await _dbContext.Permissions
              .AsNoTracking()
              .Where(p => p.GroupId == groupId)
             .ToListAsync();
        }

        public async Task<bool> HasActivePermissionsInGroupAsync(int groupId)
        {
            return await _dbSet.AsNoTracking()
            .AnyAsync(p => p.GroupId == groupId && p.IsActive == true);
        }

        public async Task<bool> IsPermissionCodeUniqueAsync(string code, int? excludeId = null)
        {
            return !await _dbContext.Permissions.AsNoTracking()
                .AnyAsync(p => p.PermissionCode == code && p.PermissionId != excludeId);
        }

      
    }
}