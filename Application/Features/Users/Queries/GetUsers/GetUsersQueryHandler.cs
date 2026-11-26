using Application.Common.Models;
using Application.DTOs.Users_Roles;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;

namespace Application.Features.Users.Queries.GetAllUser;

public class GetUsersQueryHandler : IRequestHandler<GetUsersQuery, Result<IReadOnlyList<UserListItemDto>>>
{
    private readonly IGenericRepository<User> _userRepo;
    private readonly IGenericRepository<UserRole> _userRoleRepo;

    public GetUsersQueryHandler(IGenericRepository<User> userRepo,IGenericRepository<UserRole> userRoleRepo)
    {
        _userRepo = userRepo;
        _userRoleRepo = userRoleRepo;
    }

    public async Task<Result<IReadOnlyList<UserListItemDto>>> Handle(GetUsersQuery request, CancellationToken cancellationToken)
    {
        var users = await _userRepo.GetAllAsync(
            selector: u => new
            {
                u.UserId,
                u.Username,
                u.IsActive,
                u.LastLoginDate,
                u.FailedLoginAttempts
            },
            predicate: request.IsActive.HasValue ? u => u.IsActive == request.IsActive.Value : null,
            orderBy: q => q.OrderByDescending(u => u.IsActive).ThenBy(u => u.Username));

        var activeRoles = await _userRoleRepo.GetAllAsync(
            selector: ur => new { ur.UserId, ur.RoleId, ur.Role.RoleName },
            predicate: ur => ur.IsActive && ur.Role.IsActive);

        var rolesLookup = activeRoles.ToLookup(
            ur => ur.UserId,
            ur => new UserRoleBriefDto(ur.RoleId, ur.RoleName));

        var result = users.Select(u => new UserListItemDto(
            u.UserId,
            u.Username,
            u.IsActive,
            u.LastLoginDate,
            u.FailedLoginAttempts,
            rolesLookup[u.UserId].ToList()
        )).ToList();

        return Result<IReadOnlyList<UserListItemDto>>.Success(result, 200, "تم جلب قائمة المستخدمين بنجاح.");
    }
}