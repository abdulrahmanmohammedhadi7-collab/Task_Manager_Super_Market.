using Application.Common.Models;
using Application.DTOs.Users_Roles;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;

namespace Application.Features.Users.Queries.GetUserDetailes;

public class GetUserByIdQueryHandler : IRequestHandler<GetUserByIdQuery, Result<UserDetailsDto>>
{
    private readonly IGenericRepository<User> _userRepo;
    private readonly IGenericRepository<UserRole> _userRoleRepo;

    public GetUserByIdQueryHandler(IGenericRepository<User> userRepo,IGenericRepository<UserRole> userRoleRepo)
    {
        _userRepo = userRepo;
        _userRoleRepo = userRoleRepo;
    }

    public async Task<Result<UserDetailsDto>> Handle(GetUserByIdQuery request, CancellationToken cancellationToken)
    {
        if (request.UserId <= 0)
            return Result<UserDetailsDto>.Failure("رقم المستخدم غير صالح.", 400);

        var user = await _userRepo.GetAsync(
            predicate: u => u.UserId == request.UserId,
            selector: u => new
            {
                u.UserId,
                u.Username,
                u.IsActive,
                u.LastLoginDate,
                u.FailedLoginAttempts,
                u.CreatedAt,
                u.CreatedBy,
                u.LastModified,
                u.UserModified,
                u.DeactivatedByUserId,
                u.DeactivatedDate
            });

        if (user == null)
            return Result<UserDetailsDto>.Failure("المستخدم المطلوب غير موجود.", 404);

        var roles = await _userRoleRepo.GetAllAsync(
            selector: ur => new UserRoleBriefDto(ur.RoleId, ur.Role.RoleName),
            predicate: ur => ur.UserId == user.UserId && ur.IsActive && ur.Role.IsActive,
            orderBy: q => q.OrderBy(ur => ur.Role.RoleName));

        var dto = new UserDetailsDto(
            user.UserId, user.Username, user.IsActive, user.LastLoginDate, user.FailedLoginAttempts,
            user.CreatedAt, user.CreatedBy, user.LastModified, user.UserModified,
            user.DeactivatedByUserId, user.DeactivatedDate, roles);

        return Result<UserDetailsDto>.Success(dto, 200, "تم جلب تفاصيل المستخدم بنجاح.");
    }
}