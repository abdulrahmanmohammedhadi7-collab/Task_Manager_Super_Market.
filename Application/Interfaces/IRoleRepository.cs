using Application.DTOs;
using Domain.Entities;
using System.Threading.Tasks;

namespace Application.Interfaces.Repositories
{
    public interface IRoleRepository : IGenericRepository<Role>
    {
        Task<bool> IsRoleNameUniqueAsync(string roleName, int? excludeRoleId = null);
    }
}