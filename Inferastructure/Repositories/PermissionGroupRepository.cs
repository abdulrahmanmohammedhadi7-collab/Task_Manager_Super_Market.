using Application.Interfaces.Repositories;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Inferastructure.Repositories
{
    public class PermissionGroupRepository : GenericRepository<PermissionGroup>, IPermissionGroupRepository
    {
        public PermissionGroupRepository(AppDbContext dbContext) : base(dbContext) { }

        public async Task<IReadOnlyList<PermissionGroup>> GetGroupsAsync(bool? isActive = null)
        {

            var query = _dbContext.PermissionGroups
                .AsNoTracking() 
                .OrderBy(g => g.DisplayOrder)
                .AsQueryable();

            if (isActive.HasValue)
            {
                query = query.Where(g => g.IsActive == isActive.Value);
            }

            return await query.ToListAsync();
        }

        public async Task<bool> IsGroupNameUniqueAsync(string groupName, int? excludeGroupId = null)
        {
            return !await _dbContext.PermissionGroups.AsNoTracking()
                .AnyAsync(g => g.GroupName == groupName && g.GroupId != excludeGroupId);
        }

    }
}