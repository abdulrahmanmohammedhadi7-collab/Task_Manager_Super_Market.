using Application.DTOs;
using Application.Interfaces.Repositories;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;

namespace Inferastructure.Repositories
{
    public class RoleRepository : GenericRepository<Role>, IRoleRepository
    {
        public RoleRepository(AppDbContext dbContext) : base(dbContext) { }

        public async Task<bool> IsRoleNameUniqueAsync(string roleName, int? excludeRoleId = null)
        {
            return !await _dbContext.Roles.AsNoTracking()
                .AnyAsync(r => r.RoleName == roleName && r.RoleId != excludeRoleId);
        }

    }
}