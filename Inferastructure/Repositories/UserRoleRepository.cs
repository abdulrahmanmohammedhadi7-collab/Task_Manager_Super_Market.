using Application.DTOs;
using Application.Interfaces.Repositories;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Inferastructure.Repositories
{
    public class UserRoleRepository : GenericRepository<UserRole>, IUserRoleRepository
    {
        public UserRoleRepository(AppDbContext dbContext) : base(dbContext) { }

        public async Task<UserRole?> GetUserRoleAsync(int userId, int roleId)
        {
            return await _dbContext.UserRoles
                .FirstOrDefaultAsync(ur => ur.UserId == userId && ur.RoleId == roleId);
        }

         //used in Role Class
        public async Task<bool> HasActiveUsersInRoleAsync(int roleId)
        {
            return await _dbSet.AsNoTracking()
                .AnyAsync(ur =>
                    ur.RoleId == roleId &&
                    ur.IsActive == true &&
                    ur.User.IsActive == true);
        }

        //used in Role Class
        public async Task<IReadOnlyList<UserInRoleDto>> GetUsersInRoleDtoAsync(int roleId)
        {
            return await _dbContext.UserRoles
                .Where(ur => ur.RoleId == roleId && ur.IsActive == true && ur.User.IsActive == true)
                .Select(ur => new UserInRoleDto
                {
                    UserId = ur.UserId,
                    Username = ur.User.Username,
                    AssignedAt = ur.CreatedAt
                })
                .ToListAsync();
        }

        public async Task<IReadOnlyList<UserRoleSummaryDto>> GetRolesForUserDtoAsync(int userId)
        {
            return await _dbSet
                .AsNoTracking()
                // نتأكد أن الرابط نشط والدور עצמו نشط
                .Where(ur => ur.UserId == userId && ur.IsActive == true && ur.Role.IsActive == true)
                .Select(ur => new UserRoleSummaryDto
                {
                    RoleId = ur.RoleId,
                    RoleName = ur.Role.RoleName // الـ EF Core سيقوم بعمل Join آلي هنا
                })
                .ToListAsync();
        }
    }
}