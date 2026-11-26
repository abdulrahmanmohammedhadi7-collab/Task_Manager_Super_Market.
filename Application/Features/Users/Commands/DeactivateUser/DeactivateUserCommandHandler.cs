using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;

namespace Application.Features.Users.Commands.DeactivateUser;

public class DeactivateUserCommandHandler : IRequestHandler<DeactivateUserCommand, Result<bool>>
{
    private readonly IGenericRepository<User> _userRepo;
    private readonly IGenericRepository<UserRole> _userRoleRepo;
    private readonly IPeriodRepository _periodRepo;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _dateTime;

    public DeactivateUserCommandHandler(
        IGenericRepository<User> userRepo,
        IGenericRepository<UserRole> userRoleRepo,
        IPeriodRepository periodRepo,
        ICurrentUserService currentUser,
        IDateTimeProvider dateTime)
    {
        _userRepo = userRepo;
        _userRoleRepo = userRoleRepo;
        _periodRepo = periodRepo;
        _currentUser = currentUser;
        _dateTime = dateTime;
    }

    public async Task<Result<bool>> Handle(DeactivateUserCommand request, CancellationToken cancellationToken)
    {
        int adminId = _currentUser.UserId;
        if (adminId <= 0)
            return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

        // 1. منع المستخدم من تعطيل نفسه
        if (request.UserId == adminId)
            return Result<bool>.Failure("لا يمكنك تعطيل حسابك الشخصي.", 400);

        var user = await _userRepo.GetByIdAsync(request.UserId);
        if (user == null)
            return Result<bool>.Failure("المستخدم المطلوب غير موجود.", 404);

        if (!user.IsActive)
            return Result<bool>.Failure("حساب المستخدم معطّل مسبقاً.", 409);

        // 2. منع تعطيل كاشير لديه وردية مفتوحة حالياً (يجب إغلاقها وتسليم الدرج أولاً)
        bool hasOpenPeriod = await _periodRepo.AnyAsync(
            p => p.OpenedByUserId == user.UserId && !p.IsClosed && p.IsActive);

        if (hasOpenPeriod)
            return Result<bool>.Failure("لا يمكن تعطيل هذا المستخدم لأن لديه وردية مفتوحة حالياً. أغلق الوردية أولاً.", 409);

        // 3. منع تعطيل آخر مدير نظام (IsSystem = 1) فعال في النظام
        var userSystemRoleIds = await _userRoleRepo.GetAllAsync(
            selector: ur => ur.RoleId,
            predicate: ur => ur.UserId == user.UserId && ur.IsActive && ur.Role.IsSystem && ur.Role.IsActive);

        foreach (int sysRoleId in userSystemRoleIds)
        {
            bool anotherAdminExists = await _userRoleRepo.AnyAsync(
                ur => ur.RoleId == sysRoleId && ur.UserId != user.UserId && ur.IsActive && ur.User.IsActive);

            if (!anotherAdminExists)
                return Result<bool>.Failure("لا يمكن تعطيل آخر مدير نظام فعال في السوبرماركت.", 409);
        }

        DateTime now = _dateTime.Now;
        user.IsActive = false;
        user.DeactivatedByUserId = adminId;
        user.DeactivatedDate = now;
        user.LastModified = now;
        user.UserModified = adminId;

        await _userRepo.SaveChangesAsync();

        return Result<bool>.Success(true, 200, "تم تعطيل حساب المستخدم بنجاح.");
    }
}