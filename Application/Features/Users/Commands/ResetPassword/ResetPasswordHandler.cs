using Application.Common.Models;
using Application.Interfaces;
using Application.Interfaces.Security;
using Domain.Entities;
using MediatR;


namespace Application.Features.Users.Commands.ResetPassword
{

    public class ResetPasswordHandler : IRequestHandler<ResetPasswordCommand, Result<bool>>
    {
        private readonly IGenericRepository<User> _repository;
        private readonly IPasswordHasher _passwordHasher;
        private readonly ICurrentUserService _currentUserService;

        public ResetPasswordHandler(
            IGenericRepository<User> repository,
            IPasswordHasher passwordHasher,
            ICurrentUserService currentUserService)
        {
            _repository = repository;
            _passwordHasher = passwordHasher;
            _currentUserService = currentUserService;
        }

        public async Task<Result<bool>> Handle(ResetPasswordCommand request, CancellationToken cancellationToken)
        {

            var targetUser = await _repository.GetByIdAsync(request.UserId);
            if (targetUser == null)
                return Result<bool>.Failure("المستخدم غير موجود.", 404);

            // 🌟 2. حماية الـ Super Admin: يمنع لأي شخص (حتى لو كان مديراً) أن يُغيّر باسوورد "مالك النظام" (رقم 1)!
            if (targetUser.UserId == 1 && _currentUserService.UserId != 1)
            {
                return Result<bool>.Failure("لا يمكنك إعادة تعيين كلمة المرور للمسؤول الأساسي للنظام.", 403);
            }

            // 3. التشفير والحفظ
            targetUser.PasswordHash = _passwordHasher.HashPassword(request.NewPassword);

            // 🌟 4. "العفو الإداري": نُصفر عداد الأخطاء ونفعل الحساب إن كان مقفلاً بسبب محاولات الدخول الخاطئة
            if (!targetUser.IsActive && targetUser.FailedLoginAttempts >= 5)
            {
                targetUser.IsActive = true;
                targetUser.DeactivatedByUserId = null;
                targetUser.DeactivatedDate = null;
            }
            targetUser.FailedLoginAttempts = 0;

            // 5. حقول التدقيق (Audit) - من هو المدير الذي غيّر الباسوورد؟
            targetUser.LastModified = DateTime.UtcNow;
            targetUser.UserModified = _currentUserService.UserId;

            await _repository.SaveChangesAsync();

            return Result<bool>.Success(true);
        }
    }
}
