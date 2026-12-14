using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;


namespace Application.Features.Registers.Commands.UpdateRegister
{
    public class UpdateRegisterCommandHandler : IRequestHandler<UpdateRegisterCommand, Result<bool>>
    {
        private readonly IGenericRepository<Register> _registerRepo;
        private readonly IGenericRepository<Location> _locationRepo;
        private readonly ICurrentUserService _user;
        private readonly IDateTimeProvider _dateTime;


        public UpdateRegisterCommandHandler(
            IGenericRepository<Register> registerRepo,
            IGenericRepository<Location> locationRepo,
            IPeriodRepository periodRepo,
            ICurrentUserService user,IDateTimeProvider dateTime)
        {
            _registerRepo = registerRepo;
            _locationRepo = locationRepo;
            _user = user;
            _dateTime = dateTime;
        }

        public async Task<Result<bool>> Handle(UpdateRegisterCommand request, CancellationToken cancellationToken)
        {

            if (_user.UserId <= 0)
                return Result<bool>.Failure("المستخدم غير مصرح له.", 403);

            var locationStatus = await _locationRepo.GetAsync(
                predicate: l => l.LocationId == request.LocationId, 
                selector: l => new { l.IsActive, l.LocationType });

            if (locationStatus == null)
                return Result<bool>.Failure("الموقع المحدد غير موجود.", 404); 

            if (!locationStatus.IsActive)
                return Result<bool>.Failure("الموقع المحدد معطّل حالياً.", 400);

            if (locationStatus.LocationType != LocationTypes.Branch)
                return Result<bool>.Failure("لا يمكن ربط جهاز كاشير بمخزن؛ أجهزة الكاشير تُربط بفروع البيع (BRANCH) فقط.", 400);

            // 1. جلب الجهاز متتبعاً للتعديل
            var register = await _registerRepo.GetTrackedAsync(r => r.RegisterId == request.RegisterId);

            if (register == null)
                return Result<bool>.Failure("جهاز الكاشير المطلوب غير موجود.", 404);

            if (!register.IsActive)
                return Result<bool>.Failure("لا يمكن تعديل بيانات جهاز كاشير معطّل. يرجى تفعيله أولاً.", 400);

           
            // 5. تحديث البيانات والحفظ
            register.RegisterName = request.RegisterName.Trim();
            register.LocationId = request.LocationId;
            register.LastModified = _dateTime.Now;
            register.UserModified = _user.UserId;

          
            await _registerRepo.SaveChangesAsync();

            return Result<bool>.Success(true, 200, "تم تعديل بيانات جهاز الكاشير بنجاح.");
        }
    }
}
