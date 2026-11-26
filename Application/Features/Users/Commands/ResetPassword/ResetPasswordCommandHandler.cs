using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;


namespace Application.Features.Users.Commands.ResetPassword
{

    public class ResetPasswordCommandHandler : IRequestHandler<ResetPasswordCommand, Result<bool>>
    {
        private readonly IGenericRepository<User> _userRepo;
        private readonly IPasswordHasher _passwordHasher;
        private readonly ICurrentUserService _currentUser;
        private readonly IDateTimeProvider _dateTime;

        public ResetPasswordCommandHandler(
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

        public async Task<Result<bool>> Handle(ResetPasswordCommand request, CancellationToken cancellationToken)
        {
            int adminId = _currentUser.UserId;
            if (adminId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var user = await _userRepo.GetByIdAsync(request.UserId);
            if (user == null)
                return Result<bool>.Failure("المستخدم المطلوب غير موجود.", 404);



            user.PasswordHash = _passwordHasher.HashPassword(request.NewPassword);
            user.FailedLoginAttempts = 0; // تصفير عداد المحاولات الفاشلة
            user.LastModified = _dateTime.Now;
            user.UserModified = adminId;

            await _userRepo.SaveChangesAsync();

            return Result<bool>.Success(true, 200, "تم إعادة تعيين كلمة المرور للمستخدم بنجاح.");
        }
    }
}