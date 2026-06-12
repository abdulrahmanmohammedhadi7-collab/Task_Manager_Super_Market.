using Application.DTOs;
using Application.Exceptions; 
using Application.Features.Users.Commands.UserLogin;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Application.Interfaces.Security;
using Domain.Entities;
using MediatR;

namespace Application.Features.Users.Commands.UserLogin;

public class LoginCommandHandler : IRequestHandler<LoginCommand, LoginResponse>
{
    private readonly IUserRepository _userRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IRolePermissionRepository _RolePermissionRepository; 
    private readonly IJwtProvider _jwtProvider;

    public LoginCommandHandler(
        IUserRepository userRepository,
        IRolePermissionRepository RolePermission_Repository,
        IPasswordHasher passwordHasher,
        IJwtProvider jwtProvider)
    {
        _userRepository = userRepository;
        _RolePermissionRepository = RolePermission_Repository;
        _passwordHasher = passwordHasher;
        _jwtProvider = jwtProvider;
    }

    public async Task<LoginResponse> Handle(LoginCommand request, CancellationToken cancellationToken)
    {

        var user = await _userRepository.GetUserByUsernameAsync(request.Username.Trim());

        if (user == null)
            throw new UnauthorizedException("اسم المستخدم أو كلمة المرور غير صحيحة.");

        if (!user.IsActive)
            throw new UnauthorizedException("هذا الحساب موقوف. يرجى مراجعة الإدارة.");

        bool isPasswordValid = _passwordHasher.VerifyPassword(request.Password, user.PasswordHash);

        if (!isPasswordValid)
        {
            user.FailedLoginAttempts += 1;

            if (user.FailedLoginAttempts >= 5)
            {
                user.IsActive = false;
                await _userRepository.SaveChangesAsync();
                throw new UnauthorizedException("تم حظر الحساب لتجاوز الحد المسموح من المحاولات الخاطئة. راجع الإدارة.");
            }

            await _userRepository.SaveChangesAsync();
            throw new UnauthorizedException("اسم المستخدم أو كلمة المرور غير صحيحة.");
        }


        // 4. ✅ نجاح الدخول: نصفر العداد ونحدث تاريخ الدخول
        user.FailedLoginAttempts = 0;
        user.LastLoginDate = DateTime.UtcNow;
        await _userRepository.SaveChangesAsync();

        var user_Permissions = await _RolePermissionRepository.GetPermissionCodesForUserAsync(user.UserId);

        // 6. توليد التوكن
        string token = _jwtProvider.GenerateToken(user, user_Permissions);

        return new LoginResponse
        {
            Token = token,
            ExpiresInMinutes = 720, // 12 ساعة
            Username = user.Username,
            Permissions = user_Permissions
        };
    }
}