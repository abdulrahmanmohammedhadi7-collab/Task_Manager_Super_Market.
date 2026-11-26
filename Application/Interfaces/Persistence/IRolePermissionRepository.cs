using Application.DTOs;
using Domain.Entities;

namespace Application.Interfaces.Persistence;

public interface IRolePermissionRepository : IGenericRepository<RolePermission>
{
    Task<List<string>> GetPermissionCodesForUserAsync(int userId);
 
}