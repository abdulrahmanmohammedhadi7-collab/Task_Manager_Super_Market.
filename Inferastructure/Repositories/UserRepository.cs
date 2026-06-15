using Application.Interfaces.Repositories;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;

namespace Inferastructure.Repositories
{
    public class UserRepository : GenericRepository<User>, IUserRepository
    {
        public UserRepository(AppDbContext dbContext) : base(dbContext)
        {
        }

        public async Task<User?> GetUserByUsernameAsync(string username)
        {
            return await _dbSet.FirstOrDefaultAsync(u => u.Username == username);
        }

        public async Task<bool> IsUsernameUniqueAsync(string username, int? excludeUserId = null)
        {
            return !await _dbContext.Users
                .AsNoTracking()
                .AnyAsync(u => u.Username == username && u.UserId != excludeUserId);
        }

    }
}