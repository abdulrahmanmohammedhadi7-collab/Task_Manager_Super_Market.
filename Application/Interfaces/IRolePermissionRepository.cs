using Application.DTOs;
using Domain.Entities;

namespace Application.Interfaces;

public interface IRolePermissionRepository : IGenericRepository<RolePermission>
{
    Task<List<string>> GetPermissionCodesForUserAsync(int userId);
 
}