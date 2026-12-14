using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;

namespace Application.Features.Users.Commands.UserLogin;

public class LoginCommandHandler : IRequestHandler<LoginCommand, Result<LoginResponse>>
{
    private readonly IGenericRepository<User> _userRepository;
    private readonly IGenericRepository<UserRole> _userRoleRepo;
    private readonly IRolePermissionRepository _rolePermissionRepo;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtProvider _jwtProvider;
    private readonly IDateTimeProvider _dateTime;

    public LoginCommandHandler(
        IGenericRepository<User> userRepository,
        IGenericRepository<UserRole> userRoleRepo,
        IRolePermissionRepository rolePermissionRepo,
        IPasswordHasher passwordHasher,
        IJwtProvider jwtProvider,
        IDateTimeProvider dateTime)
    {
        _userRepository = userRepository;
        _userRoleRepo = userRoleRepo;
        _rolePermissionRepo = rolePermissionRepo;
        _passwordHasher = passwordHasher;
        _jwtProvider = jwtProvider;
        _dateTime = dateTime;
    }

    public async Task<Result<LoginResponse>> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var user = await _userRepository.GetTrackedAsync(u => u.Username == request.Username.Trim());

        if (user == null)
            return Result<LoginResponse>.Failure("اسم المستخدم أو كلمة المرور غير صحيحة.", 401);

        if (!user.IsActive)
            return Result<LoginResponse>.Failure("هذا الحساب موقوف. يرجى مراجعة الإدارة.", 403);

        DateTime now = _dateTime.Now;
        bool isPasswordValid = _passwordHasher.VerifyPassword(request.Password, user.PasswordHash);

        if (!isPasswordValid)
        {
            user.FailedLoginAttempts += 1;
            user.LastModified = now;
            user.UserModified = user.UserId;

            if (user.FailedLoginAttempts >= 5)
            {
                // تعبئة حقول التعطيل لاحترام قيد CK_Users_Deactivation
                user.IsActive = false;
                user.DeactivatedByUserId = user.UserId;
                user.DeactivatedDate = now;
                await _userRepository.SaveChangesAsync();

                return Result<LoginResponse>.Failure("تم حظر الحساب لتجاوز الحد المسموح من المحاولات الخاطئة. راجع الإدارة.", 403);
            }

            await _userRepository.SaveChangesAsync();
            return Result<LoginResponse>.Failure("اسم المستخدم أو كلمة المرور غير صحيحة.", 401);
        }

        // 1. جلب الأدوار والصلاحيات بالتتابع (وليس Task.WhenAll لأن DbContext غير Thread-Safe!)
        var roles = await _userRoleRepo.GetAllAsync(
            selector: ur => ur.Role.RoleName,
            predicate: ur => ur.UserId == user.UserId && ur.IsActive && ur.Role.IsActive);

        if (roles.Count == 0)
            return Result<LoginResponse>.Failure("لا يوجد لهذا الحساب أي دور وظيفي مفعل حالياً. راجع الإدارة.", 403);

        var permissions = await _rolePermissionRepo.GetPermissionCodesForUserAsync(user.UserId);
        var distinctPermissions = permissions.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        // 2. نجاح الدخول: تصفير عداد المحاولات وتحديث آخر دخول
        user.FailedLoginAttempts = 0;
        user.LastLoginDate = now;
        user.LastModified = now;
        user.UserModified = user.UserId;
        await _userRepository.SaveChangesAsync();

        // 3. توليد التوكن
        string token = _jwtProvider.GenerateToken(user, distinctPermissions);

        var loginResponse = new LoginResponse
        {
            Token = token,
            ExpiresInMinutes = 720, // يطابق Jwt:ExpireHours
            UserId = user.UserId,
            Username = user.Username,
            Roles = roles.ToArray(),
            Permissions = distinctPermissions
        };

        return Result<LoginResponse>.Success(loginResponse, 200, "تم تسجيل الدخول بنجاح.");
    }
}