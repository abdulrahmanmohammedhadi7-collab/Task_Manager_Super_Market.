using Domain.Entities;
using System.Threading.Tasks;

namespace Application.Interfaces.Repositories
{
    public interface IUserRepository : IGenericRepository<User>
    {
        Task<bool> IsUsernameUniqueAsync(string username, int? excludeUserId = null);

        Task<User?> GetUserByUsernameAsync(string username);
   
    }
}