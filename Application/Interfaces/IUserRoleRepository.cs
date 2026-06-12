using Application.DTOs;
using Domain.Entities;
using System.Threading.Tasks;

namespace Application.Interfaces.Repositories
{
    public interface IUserRoleRepository : IGenericRepository<UserRole>
    {
        Task<UserRole?> GetUserRoleAsync(int userId, int roleId);
        Task<bool> HasActiveUsersInRoleAsync(int roleId);
        Task<IReadOnlyList<UserInRoleDto>> GetUsersInRoleDtoAsync(int roleId);
        Task<IReadOnlyList<UserRoleSummaryDto>> GetRolesForUserDtoAsync(int userId);

    }
}