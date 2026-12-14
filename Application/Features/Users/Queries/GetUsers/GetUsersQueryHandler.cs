using Application.Common.Models;
using Application.DTOs.Users_Roles;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;

namespace Application.Features.Users.Queries.GetAllUser;

public class GetUsersQueryHandler : IRequestHandler<GetUsersQuery, Result<IReadOnlyList<UserListItemDto>>>
{
    private readonly IGenericRepository<User> _userRepo;

    public GetUsersQueryHandler(IGenericRepository<User> userRepo)
    {
        _userRepo = userRepo;
    }

    public async Task<Result<IReadOnlyList<UserListItemDto>>> Handle(GetUsersQuery request, CancellationToken cancellationToken)
    {

        var result = await _userRepo.GetAllAsync(
            selector: u => new UserListItemDto(
                u.UserId,
                u.Username,
                u.IsActive,
                u.LastLoginDate,
                u.FailedLoginAttempts,
                u.UserRoles
                    .Where(ur => ur.IsActive && ur.Role.IsActive)
                    .OrderBy(ur => ur.Role.RoleName)
                    .Select(ur => new UserRoleBriefDto(ur.RoleId, ur.Role.RoleName))
                    .ToList()
            ),
            predicate: request.IsActive.HasValue ? u => u.IsActive == request.IsActive.Value : null,
            orderBy: q => q.OrderByDescending(u => u.IsActive).ThenBy(u => u.Username));

        return Result<IReadOnlyList<UserListItemDto>>.Success(result, 200, "تم جلب قائمة المستخدمين بنجاح.");
    }
}