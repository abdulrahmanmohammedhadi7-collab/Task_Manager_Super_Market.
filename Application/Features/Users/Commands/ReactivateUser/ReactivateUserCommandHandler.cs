using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;

namespace Application.Features.Users.Commands.ReactivateUser;

    public class ReactivateUserCommandHandler : IRequestHandler<ReactivateUserCommand, Result<bool>>
    {
        private readonly IGenericRepository<User> _userRepo;
        private readonly ICurrentUserService _currentUser;
        private readonly IDateTimeProvider _dateTime;

        public ReactivateUserCommandHandler(
            IGenericRepository<User> userRepo,
            ICurrentUserService currentUser,
            IDateTimeProvider dateTime)
        {
            _userRepo = userRepo;
            _currentUser = currentUser;
            _dateTime = dateTime;
        }

        public async Task<Result<bool>> Handle(ReactivateUserCommand request, CancellationToken cancellationToken)
        {
            int adminId = _currentUser.UserId;
            if (adminId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var user = await _userRepo.GetByIdAsync(request.UserId);
            if (user == null)
                return Result<bool>.Failure("المستخدم المطلوب غير موجود.", 404);

            if (user.IsActive)
                return Result<bool>.Failure("حساب المستخدم مفعّل بالفعل.", 409);

            user.IsActive = true;
            user.FailedLoginAttempts = 0; // تصفير عداد المحاولات الخاطئة لفك الحظر
            user.DeactivatedByUserId = null;
            user.DeactivatedDate = null;
            user.LastModified = _dateTime.Now;
            user.UserModified = adminId;

            await _userRepo.SaveChangesAsync();

            return Result<bool>.Success(true, 200, "تم إعادة تفعيل حساب المستخدم بنجاح.");
        }
    }