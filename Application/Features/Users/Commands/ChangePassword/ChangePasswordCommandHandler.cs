using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;

namespace Application.Features.Users.Commands.ChangePassword;


public class ChangePasswordCommandHandler : IRequestHandler<ChangePasswordCommand, Result<bool>>
{
    private readonly IGenericRepository<User> _userRepo;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _dateTime;

    public ChangePasswordCommandHandler(
        IGenericRepository<User> userRepo,
        IPasswordHasher passwordHasher,
        ICurrentUserService currentUser,
        IDateTimeProvider dateTime)
    {
        _userRepo = userRepo;
        _passwordHasher = passwordHasher;
        _currentUser = currentUser;
        _dateTime = dateTime;
    }

    public async Task<Result<bool>> Handle(ChangePasswordCommand request, CancellationToken cancellationToken)
    {
        int userId = _currentUser.UserId;
        if (userId <= 0)
            return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

        var user = await _userRepo.GetByIdAsync(userId);
        if (user == null || !user.IsActive)
            return Result<bool>.Failure("الحساب غير موجود أو موقوف.", 404);

        if (!_passwordHasher.VerifyPassword(request.CurrentPassword, user.PasswordHash))
            return Result<bool>.Failure("كلمة المرور الحالية غير صحيحة.", 400);

        user.PasswordHash = _passwordHasher.HashPassword(request.NewPassword);
        user.LastModified = _dateTime.Now;
        user.UserModified = userId;

        await _userRepo.SaveChangesAsync();

        return Result<bool>.Success(true, 200, "تم تغيير كلمة المرور بنجاح.");
    }
}