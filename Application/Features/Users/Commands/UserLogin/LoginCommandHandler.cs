using Application.Common.Models;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Application.Interfaces.Security;
using Domain.Entities;
using MediatR;

namespace Application.Features.Users.Commands.UserLogin;

public class LoginCommandHandler : IRequestHandler<LoginCommand, Result<LoginResponse>>
{
    private readonly IGenericRepository<User> _userRepository;
    private readonly IGenericRepository<UserRole> _userRoleRepo;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IRolePermissionRepository _RolePermissionRepository; 
    private readonly IJwtProvider _jwtProvider;

    public LoginCommandHandler(IGenericRepository<User> userRepository, IGenericRepository<UserRole> userRoleRepo,
        IRolePermissionRepository RolePermission_Repository, IPasswordHasher passwordHasher,IJwtProvider jwtProvider)
    {
        _userRepository = userRepository;
        _userRoleRepo = userRoleRepo;
        _RolePermissionRepository = RolePermission_Repository;
        _passwordHasher = passwordHasher;
        _jwtProvider = jwtProvider;
    }

    public async Task<Result<LoginResponse>> Handle(LoginCommand request, CancellationToken cancellationToken)
    {

        var user = await _userRepository.GetTrackedAsync(u => u.Username == request.Username.Trim());

        if (user == null)
           return Result<LoginResponse>.Failure("اسم المستخدم أو كلمة المرور غير صحيحة.",404);

        if (!user.IsActive)
            return Result<LoginResponse>.Failure("هذا الحساب موقوف. يرجى مراجعة الإدارة.");

        bool isPasswordValid = _passwordHasher.VerifyPassword(request.Password, user.PasswordHash);

        if (!isPasswordValid)
        {
            user.FailedLoginAttempts += 1;

            if (user.FailedLoginAttempts >= 5)
            {
                user.IsActive = false;
                await _userRepository.SaveChangesAsync();
                return Result<LoginResponse>.Failure("تم حظر الحساب لتجاوز الحد المسموح من المحاولات الخاطئة. راجع الإدارة.",403);
            }

            await _userRepository.SaveChangesAsync();
            return Result<LoginResponse>.Failure("اسم المستخدم أو كلمة المرور غير صحيحة.",404);
        }


        // 4. ✅ نجاح الدخول: نصفر العداد ونحدث تاريخ الدخول
        user.FailedLoginAttempts = 0;
        user.LastLoginDate = DateTime.UtcNow;
        await _userRepository.SaveChangesAsync();


        var rolesTask = _userRoleRepo.GetAllAsync(predicate: ur => ur.UserId == user.UserId && ur.IsActive == true && ur.Role.IsActive == true,
                                                  selector: ur => ur.Role.RoleName);

        var permissionsTask =  _RolePermissionRepository.GetPermissionCodesForUserAsync(user.UserId);

        await Task.WhenAll(rolesTask, permissionsTask);

        var roleNames = rolesTask.Result.ToArray();
        var userPermissions = permissionsTask.Result.ToList();

        // 6. توليد التوكن
        string token = _jwtProvider.GenerateToken(user, userPermissions);

        var loginresponse = new LoginResponse
        {
            Token = token,
            ExpiresInMinutes = 720, // 12 ساعة
            Username = user.Username,
            Roles = roleNames,
            Permissions = userPermissions
        };

        return Result<LoginResponse>.Success(loginresponse);
    }
}