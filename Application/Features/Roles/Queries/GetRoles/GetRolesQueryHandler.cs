using Application.Common.Models;
using Application.DTOs.Users_Roles;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;


namespace Application.Features.Roles.Queries.GetAllRoles;

public class GetRolesQueryHandler : IRequestHandler<GetRolesQuery, Result<IReadOnlyList<RoleListItemDto>>>
{
    private readonly IGenericRepository<Role> _roleRepo;
    private readonly IGenericRepository<UserRole> _userRoleRepo;
    private readonly IGenericRepository<RolePermission> _rolePermRepo;

    public GetRolesQueryHandler(IGenericRepository<Role> roleRepo,IGenericRepository<UserRole> userRoleRepo,
        IGenericRepository<RolePermission> rolePermRepo)
    {
        _roleRepo = roleRepo;
        _userRoleRepo = userRoleRepo;
        _rolePermRepo = rolePermRepo;
    }

    public async Task<Result<IReadOnlyList<RoleListItemDto>>> Handle(GetRolesQuery request, CancellationToken cancellationToken)
    {
        var roles = await _roleRepo.GetAllAsync(
            selector: r => new { r.RoleId, r.RoleName, r.IsSystem, r.IsActive },
            predicate: request.IsActive.HasValue ? r => r.IsActive == request.IsActive.Value : null,
            orderBy: q => q.OrderByDescending(r => r.IsSystem).ThenBy(r => r.RoleName));

        var userCounts = (await _userRoleRepo.GetAllAsync(
            selector: ur => ur.RoleId,
            predicate: ur => ur.IsActive && ur.User.IsActive))
            .GroupBy(id => id)
            .ToDictionary(g => g.Key, g => g.Count());

        var permCounts = (await _rolePermRepo.GetAllAsync(
            selector: rp => rp.RoleId,
            predicate: rp => rp.IsActive && rp.Permission.IsActive))
            .GroupBy(id => id)
            .ToDictionary(g => g.Key, g => g.Count());

        var list = roles.Select(r => new RoleListItemDto(
            r.RoleId,
            r.RoleName,
            r.IsSystem,
            r.IsActive,
            userCounts.GetValueOrDefault(r.RoleId, 0),
            permCounts.GetValueOrDefault(r.RoleId, 0)
        )).ToList();

        return Result<IReadOnlyList<RoleListItemDto>>.Success(list, 200, "تم جلب قائمة الأدوار الوظيفية بنجاح.");
    }
}