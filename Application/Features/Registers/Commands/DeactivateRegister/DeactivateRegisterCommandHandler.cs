using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;


namespace Application.Features.Registers.Commands.DeactivateRegister
{
    public class DeactivateRegisterCommandHandler : IRequestHandler<DeactivateRegisterCommand, Result<bool>>
    {
        private readonly IGenericRepository<Register> _registerRepo;
        private readonly IPeriodRepository _periodRepo;
        private readonly ICurrentUserService _user;
        private readonly IDateTimeProvider _dateTime;


        public DeactivateRegisterCommandHandler(
            IGenericRepository<Register> registerRepo, IPeriodRepository periodRepo,
            ICurrentUserService user,IDateTimeProvider dateTime)
        {
            _registerRepo = registerRepo;
            _periodRepo = periodRepo;
            _user = user;
            _dateTime = dateTime;
        }

        public async Task<Result<bool>> Handle(DeactivateRegisterCommand request, CancellationToken cancellationToken)
        {

            if (_user.UserId <= 0)
                return Result<bool>.Failure("المستخدم غير مصرح له.", 403);

            var register = await _registerRepo.GetTrackedAsync(r => r.RegisterId == request.RegisterId);

            if (register == null)
                return Result<bool>.Failure("جهاز الكاشير المطلوب غير موجود.", 404);

            if (!register.IsActive)
                return Result<bool>.Failure("جهاز الكاشير معطّل مسبقاً.", 409);

            // يمنع تعطيل الجهاز إذا كانت عليه وردية مفتوحة حالياً
            bool hasOpenPeriod = await _periodRepo.AnyAsync(
                p => p.RegisterId == register.RegisterId && !p.IsClosed && p.IsActive);

            if (hasOpenPeriod)
            {
                return Result<bool>.Failure(
                    "لا يمكن تعطيل جهاز الكاشير لوجود وردية مفتوحة عليه حالياً. يجب إغلاق الوردية أولاً.", 409);
            }

            DateTime now = _dateTime.Now;

            register.IsActive = false;
            register.DeactivatedByUserId = _user.UserId;
            register.DeactivatedDate = now;
            register.LastModified = now;
            register.UserModified = _user.UserId;

            await _registerRepo.SaveChangesAsync();

            return Result<bool>.Success(true, 200, "تم تعطيل جهاز الكاشير بنجاح.");
        }
    }
}
