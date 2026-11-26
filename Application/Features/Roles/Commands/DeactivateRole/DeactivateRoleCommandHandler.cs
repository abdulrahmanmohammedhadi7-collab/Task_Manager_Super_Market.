using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;

namespace Application.Features.Roles.Commands.DeactivateRole;
public class DeactivateRoleCommandHandler : IRequestHandler<DeactivateRoleCommand, Result<bool>>
{
    private readonly IGenericRepository<Role> _roleRepo;
    private readonly IGenericRepository<UserRole> _userRoleRepo;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _dateTime;

    public DeactivateRoleCommandHandler(IGenericRepository<Role> roleRepo,IGenericRepository<UserRole> userRoleRepo,
        ICurrentUserService currentUser,IDateTimeProvider dateTime)
    {
        _roleRepo = roleRepo;
        _userRoleRepo = userRoleRepo;
        _currentUser = currentUser;
        _dateTime = dateTime;
    }

    public async Task<Result<bool>> Handle(DeactivateRoleCommand request, CancellationToken cancellationToken)
    {
        int adminId = _currentUser.UserId;
        if (adminId <= 0)
            return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

        var role = await _roleRepo.GetByIdAsync(request.RoleId);
        if (role == null)
            return Result<bool>.Failure("الدور الوظيفي المطلوب غير موجود.", 404);

        if (!role.IsActive)
            return Result<bool>.Failure("الدور الوظيفي معطّل مسبقاً.", 409);

        if (role.IsSystem)
            return Result<bool>.Failure("لا يمكن تعطيل دور أساسي محمي في النظام.", 400);

        bool hasActiveUsers = await _userRoleRepo.AnyAsync(
            ur => ur.RoleId == role.RoleId && ur.IsActive && ur.User.IsActive);

        if (hasActiveUsers)
            return Result<bool>.Failure("لا يمكن تعطيل هذا الدور لوجود مستخدمين فعالين مرتبطين به حالياً. انقلهم لدور آخر أولاً.", 409);

        DateTime now = _dateTime.Now;
        role.IsActive = false;
        role.DeactivatedByUserId = adminId;
        role.DeactivatedDate = now;
        role.LastModified = now;
        role.UserModified = adminId;

        await _roleRepo.SaveChangesAsync();
        return Result<bool>.Success(true, 200, "تم تعطيل الدور الوظيفي بنجاح.");
    }
}