using Application.Common.Models;
using Application.Interfaces;
using Application.Interfaces.Security; 
using Domain.Entities;
using MediatR;

namespace Application.Features.Users.Commands.ChangePassword;

public class ChangePasswordHandler : IRequestHandler<ChangePasswordCommand,Result<bool>>
{
    private readonly IGenericRepository<User> _repository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ICurrentUserService _currentUserService; 

    public ChangePasswordHandler(
        IGenericRepository<User> repository,
        IPasswordHasher passwordHasher,
        ICurrentUserService currentUserService)
    {
        _repository = repository;
        _passwordHasher = passwordHasher;
        _currentUserService = currentUserService;
    }

    public async Task<Result<bool>> Handle(ChangePasswordCommand request, CancellationToken cancellationToken)
    {
        int currentUserId = _currentUserService.UserId;

        var user = await _repository.GetByIdAsync(currentUserId);

        if (user == null)
           return Result<bool>.Failure("لا يمكن تغيير كلمة السر لان المستخدم غير موجود",404);

        if (!user.IsActive)
            return Result<bool>.Failure("لا يمكن تغيير كلمة السر لان المستخدم معطل");

        // 3. التحقق من أن كلمة المرور "القديمة" صحيحة
        if (!_passwordHasher.VerifyPassword(request.OldPassword, user.PasswordHash))
            return Result<bool>.Failure("كلمة المرور الحالية غير صحيحة.");

        // 4. تشفير كلمة المرور "الجديدة" وحفظها
        user.PasswordHash = _passwordHasher.HashPassword(request.NewPassword);

        // 5. توثيق التعديل (Audit)
        user.LastModified = DateTime.UtcNow;
        user.UserModified = currentUserId;

        // 6. حفظ التغييرات
        await _repository.SaveChangesAsync();

        return Result<bool>.Success(true);
    }
}