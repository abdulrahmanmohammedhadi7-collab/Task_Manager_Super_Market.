using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;
using System;


namespace Application.Features.Registers.Commands.ReactivateRegister
{
    public class ActivateRegisterCommandHandler : IRequestHandler<ReactivateRegisterCommand, Result<bool>>
    {
        private readonly IGenericRepository<Register> _registerRepo;
        private readonly IGenericRepository<Location> _locationRepo;
        private readonly ICurrentUserService _user;
        private readonly IDateTimeProvider _dateTime;


        public ActivateRegisterCommandHandler(
            IGenericRepository<Register> registerRepo, IGenericRepository<Location> locationRepo,
            ICurrentUserService user,IDateTimeProvider dateTime)
        {
            _registerRepo = registerRepo;
            _locationRepo = locationRepo;
            _user = user;
            _dateTime = dateTime;
        }

        public async Task<Result<bool>> Handle(ReactivateRegisterCommand request, CancellationToken cancellationToken)
        {

            if (_user.UserId <= 0)
                return Result<bool>.Failure("المستخدم غير مصرح له.", 403);

            var register = await _registerRepo.GetTrackedAsync(r => r.RegisterId == request.RegisterId);

            if (register == null)
                return Result<bool>.Failure("جهاز الكاشير المطلوب غير موجود.", 404);

            if (register.IsActive)
                return Result<bool>.SuccessWithNote(true,true,"جهاز الكاشير مفعّل بالفعل.");

            // فحص صحة الروابط: لا يمكن تفعيل جهاز تابع لفرع معطّل
            var locationStatus = await _locationRepo.GetAsync(
                predicate: l => l.LocationId == register.LocationId,
                selector: l => new { l.IsActive, l.LocationType });


            if (locationStatus == null)
                return Result<bool>.Failure("الموقع المحدد غير موجود.", 404); // (أو Result<bool> في Update و Activate)

            if (!locationStatus.IsActive)
                return Result<bool>.Failure("الموقع المحدد معطّل حالياً.", 400);

            if (locationStatus.LocationType != LocationTypes.Branch)
                return Result<bool>.Failure("لا يمكن ربط جهاز كاشير بمخزن؛ أجهزة الكاشير تُربط بفروع البيع (BRANCH) فقط.", 400);

            DateTime now = _dateTime.Now;

            register.IsActive = true;
            register.DeactivatedByUserId = null;
            register.DeactivatedDate = null;
            register.LastModified = now;
            register.UserModified = _user.UserId;

            await _registerRepo.SaveChangesAsync();

            return Result<bool>.Success(true, 200, "تم تفعيل جهاز الكاشير بنجاح.");
        }
    }
}
