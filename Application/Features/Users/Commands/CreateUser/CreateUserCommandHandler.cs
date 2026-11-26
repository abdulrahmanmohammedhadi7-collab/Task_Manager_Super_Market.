using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;

namespace Application.Features.Users.Commands.CreateUser;

public class CreateUserCommandHandler : IRequestHandler<CreateUserCommand, Result<int>>
{
    private readonly IGenericRepository<User> _userRepo;
    private readonly IGenericRepository<Role> _roleRepo;
    private readonly IGenericRepository<UserRole> _userRoleRepo;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _dateTime;
    private readonly IUnitOfWork _unitOfWork;

    public CreateUserCommandHandler(
        IGenericRepository<User> userRepo,
        IGenericRepository<Role> roleRepo,
        IGenericRepository<UserRole> userRoleRepo,
        IPasswordHasher passwordHasher,
        ICurrentUserService currentUser,
        IDateTimeProvider dateTime,
        IUnitOfWork unitOfWork)
    {
        _userRepo = userRepo;
        _roleRepo = roleRepo;
        _userRoleRepo = userRoleRepo;
        _passwordHasher = passwordHasher;
        _currentUser = currentUser;
        _dateTime = dateTime;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<int>> Handle(CreateUserCommand request, CancellationToken cancellationToken)
    {
        int adminId = _currentUser.UserId;
        if (adminId <= 0)
            return Result<int>.Failure("بيانات المستخدم غير صالحة.", 401);

        // 1. فحص صحة وفعالية جميع الأدوار المختارة في استعلام واحد
        var requestedRoleIds = request.RoleIds.Distinct().ToList();
        var activeRoles = await _roleRepo.GetAllAsync(
            selector: r => r.RoleId,
            predicate: r => requestedRoleIds.Contains(r.RoleId) && r.IsActive);

        if (activeRoles.Count != requestedRoleIds.Count)
            return Result<int>.Failure("أحد الأدوار الوظيفية المختارة غير موجود أو معطّل.", 400);

        DateTime now = _dateTime.Now;

        // 2. حفظ المستخدم وأدواره في معاملة ذرية واحدة عبر IUnitOfWork
        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            var user = new User
            {
                Username = request.Username.Trim(),
                PasswordHash = _passwordHasher.HashPassword(request.Password),
                IsActive = true,
                FailedLoginAttempts = 0,
                CreatedAt = now,
                CreatedBy = adminId,
                LastModified = now,
                UserModified = adminId
            };

            await _userRepo.AddAsync(user);
            await _unitOfWork.SaveChangesAsync(cancellationToken); // لتوليد user.UserId داخل المعاملة

            foreach (int roleId in requestedRoleIds)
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

            await _unitOfWork.CommitTransactionAsync(cancellationToken);

            return Result<int>.Success(user.UserId, 201, "تم إنشاء المستخدم وربط أدواره الوظيفية بنجاح.");
        }
        catch (Exception ex)
        {
            await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            return Result<int>.Failure($"حدث خطأ داخلي أثناء إنشاء المستخدم: {ex.Message}", 500);
        }
    }
}