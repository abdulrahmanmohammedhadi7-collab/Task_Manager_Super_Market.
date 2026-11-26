using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;
using System;

namespace Application.Features.Users.Commands.UpdateUser;

public class UpdateUserCommandHandler : IRequestHandler<UpdateUserCommand, Result<bool>>
{
    private readonly IGenericRepository<User> _userRepo;
    private readonly IGenericRepository<Role> _roleRepo;
    private readonly IGenericRepository<UserRole> _userRoleRepo;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _dateTime;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateUserCommandHandler(
        IGenericRepository<User> userRepo,
        IGenericRepository<Role> roleRepo,
        IGenericRepository<UserRole> userRoleRepo,
        ICurrentUserService currentUser,
        IDateTimeProvider dateTime,
        IUnitOfWork unitOfWork)
    {
        _userRepo = userRepo;
        _roleRepo = roleRepo;
        _userRoleRepo = userRoleRepo;
        _currentUser = currentUser;
        _dateTime = dateTime;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> Handle(UpdateUserCommand request, CancellationToken cancellationToken)
    {
        int adminId = _currentUser.UserId;
        if (adminId <= 0)
            return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

        var user = await _userRepo.GetByIdAsync(request.UserId);
        if (user == null)
            return Result<bool>.Failure("المستخدم المطلوب غير موجود.", 404);

        if (!user.IsActive)
            return Result<bool>.Failure("لا يمكن تعديل بيانات مستخدم موقوف. يرجى تفعيله أولاً.", 400);

        // 1. فحص فعالية جميع الأدوار المطلوبة
        var requestedRoleIds = request.RoleIds.Distinct().ToList();
        var activeRoles = await _roleRepo.GetAllAsync(
            selector: r => r.RoleId,
            predicate: r => requestedRoleIds.Contains(r.RoleId) && r.IsActive);

        if (activeRoles.Count != requestedRoleIds.Count)
            return Result<bool>.Failure("أحد الأدوار الوظيفية المختارة غير موجود أو معطّل.", 400);

        // 2. جلب أدوار المستخدم الحالية (الفعالة والمعطّلة سابقاً) للمزامنة
        var existingUserRoles = await _userRoleRepo.GetListTrackedAsync(ur => ur.UserId == user.UserId);
        var requestedSet = requestedRoleIds.ToHashSet();

        // 3. حماية أمان النظام: فحص هل يتم سحب دور نظامي أساسي (مثل Admin)
        var systemRoleIds = await _roleRepo.GetAllAsync(
            selector: r => r.RoleId,
            predicate: r => r.IsSystem && r.IsActive);

        foreach (int sysRoleId in systemRoleIds)
        {
            bool currentlyHasSysRole = existingUserRoles.Any(ur => ur.RoleId == sysRoleId && ur.IsActive);
            bool removingSysRole = currentlyHasSysRole && !requestedSet.Contains(sysRoleId);

            if (removingSysRole)
            {
                if (user.UserId == adminId)
                    return Result<bool>.Failure("لا يمكنك سحب الدور الإداري الأساسي من حسابك الشخصي.", 400);

                bool anotherAdminExists = await _userRoleRepo.AnyAsync(
                    ur => ur.RoleId == sysRoleId && ur.UserId != user.UserId && ur.IsActive && ur.User.IsActive);

                if (!anotherAdminExists)
                    return Result<bool>.Failure("لا يمكن سحب الدور الإداري الأساسي من آخر مدير فعال في النظام.", 409);
            }
        }

        DateTime now = _dateTime.Now;

        // 4. تحديث الاسم + مزامنة الأدوار داخل Transaction واحدة
        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            user.Username = request.Username.Trim();
            user.LastModified = now;
            user.UserModified = adminId;

            var existingMap = existingUserRoles.ToDictionary(ur => ur.RoleId);

            // أ) تعطيل الأدوار التي أُزيلت، وإعادة تفعيل الأدوار التي كانت معطلة سابقاً وأُعيد اختيارها
            foreach (var existing in existingUserRoles)
            {
                if (requestedSet.Contains(existing.RoleId))
                {
                    if (!existing.IsActive)
                    {
                        existing.IsActive = true;
                        existing.DeactivatedByUserId = null;
                        existing.DeactivatedDate = null;
                        existing.LastModified = now;
                        existing.UserModified = adminId;
                    }
                }
                else if (existing.IsActive)
                {
                    existing.IsActive = false;
                    existing.DeactivatedByUserId = adminId;
                    existing.DeactivatedDate = now;
                    existing.LastModified = now;
                    existing.UserModified = adminId;
                }
            }

            // ب) إضافة الأدوار الجديدة كلياً التي لم تُمنح للمستخدم من قبل
            foreach (int roleId in requestedRoleIds)
            {
                if (!existingMap.ContainsKey(roleId))
                {
                    await _userRoleRepo.AddAsync(new UserRole
                    {
                        UserId = user.UserId,
                        RoleId = roleId,
                        IsActive = true,
                        CreatedAt = now,
                        CreatedBy = adminId,
                        LastModified = now,
                        UserModified = adminId
                    });
                }
            }

            await _unitOfWork.CommitTransactionAsync(cancellationToken);

            return Result<bool>.Success(true, 200, "تم تحديث بيانات المستخدم وأدواره الوظيفية بنجاح.");
        }
        catch (Exception ex)
        {
            await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            return Result<bool>.Failure($"حدث خطأ داخلي أثناء تحديث بيانات المستخدم: {ex.Message}", 500);
        }
    }
}