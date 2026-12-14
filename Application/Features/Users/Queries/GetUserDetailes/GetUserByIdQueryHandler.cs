using Application.Common.Models;
using Application.DTOs.Users_Roles;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;

namespace Application.Features.Users.Queries.GetUserDetailes;

public class GetUserByIdQueryHandler : IRequestHandler<GetUserByIdQuery, Result<UserDetailsDto>>
{
    private readonly IGenericRepository<User> _userRepo;

    public GetUserByIdQueryHandler(IGenericRepository<User> userRepo)
    {
        _userRepo = userRepo;
    }

    public async Task<Result<UserDetailsDto>> Handle(GetUserByIdQuery request, CancellationToken cancellationToken)
    {

        if (request.UserId <= 0)
            return Result<UserDetailsDto>.Failure("رقم المستخدم غير صالح.", 400);

        var dto = await _userRepo.GetAsync(
            predicate: u => u.UserId == request.UserId,
            selector: u => new UserDetailsDto(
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
                u.DeactivatedDate,
                u.UserRoles // ⚠️ تأكد من اسم الخاصية في User.cs
                    .Where(ur => ur.IsActive && ur.Role.IsActive)
                    .OrderBy(ur => ur.Role.RoleName)
                    .Select(ur => new UserRoleBriefDto(ur.RoleId, ur.Role.RoleName))
                    .ToList()
            ));

        if (dto == null)
            return Result<UserDetailsDto>.Failure("المستخدم المطلوب غير موجود.", 404);

        return Result<UserDetailsDto>.Success(dto, 200, "تم جلب تفاصيل المستخدم بنجاح.");
    }
}