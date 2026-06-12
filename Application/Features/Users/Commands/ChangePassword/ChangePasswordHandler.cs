using Application.Exceptions;
using Application.Interfaces;
using Application.Interfaces.Security; // مسار הـ IPasswordHasher
using Domain.Entities;
using FV = FluentValidation;
using FVResults = FluentValidation.Results;
using MediatR;
using System.ComponentModel.DataAnnotations;

namespace Application.Features.Users.Commands.ChangePassword;

public class ChangePasswordHandler : IRequestHandler<ChangePasswordCommand, bool>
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

    public async Task<bool> Handle(ChangePasswordCommand request, CancellationToken cancellationToken)
    {
        int currentUserId = _currentUserService.UserId;

        var user = await _repository.GetByIdAsync(currentUserId);
        if (user == null || !user.IsActive)
            throw new UnauthorizedAccessException("الحساب غير موجود أو تم إيقافه.");

        // 3. التحقق من أن كلمة المرور "القديمة" صحيحة
        bool isOldPasswordValid = _passwordHasher.VerifyPassword(request.OldPassword, user.PasswordHash);
        if (!isOldPasswordValid)
            throw new BadRequestException("كلمة المرور الحالية غير صحيحة.");

        // 4. تشفير كلمة المرور "الجديدة" وحفظها
        user.PasswordHash = _passwordHasher.HashPassword(request.NewPassword);

        // 5. توثيق التعديل (Audit)
        user.LastModified = DateTime.UtcNow;
        user.UserModified = currentUserId;

        // 6. حفظ التغييرات
        await _repository.UpdateAsync(user);
        await _repository.SaveChangesAsync();

        return true;
    }
}