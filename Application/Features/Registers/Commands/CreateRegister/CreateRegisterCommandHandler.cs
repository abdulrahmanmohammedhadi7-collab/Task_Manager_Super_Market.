using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;


namespace Application.Features.Registers.Commands.CreateRegister
{
    public class CreateRegisterCommandHandler : IRequestHandler<CreateRegisterCommand, Result<int>>
    {
        private readonly IGenericRepository<Register> _registerRepo;
        private readonly IGenericRepository<Location> _locationRepo;
        private readonly ICurrentUserService _user;
        private readonly IDateTimeProvider _dateTime;

        public CreateRegisterCommandHandler(
            IGenericRepository<Register> registerRepo,
            IGenericRepository<Location> locationRepo,
            ICurrentUserService user,IDateTimeProvider dateTime)
        {
            _registerRepo = registerRepo;
            _locationRepo = locationRepo;
            _user = user;
            _dateTime = dateTime;
        }

        public async Task<Result<int>> Handle(CreateRegisterCommand request, CancellationToken cancellationToken)
        {

            if (_user.UserId <= 0)
                return Result<int>.Failure("المستخدم غير مصرح له.", 403);

            // 1. فحص صحة الروابط: هل الفرع موجود وفعال؟
            var locationStatus = await _locationRepo.GetAsync(
                  predicate: l => l.LocationId == request.LocationId, // (وفي ActivateRegister استخدم register.LocationId)
                 selector: l => new { l.IsActive, l.LocationType });

            if (locationStatus == null)
                return Result<int>.Failure("الموقع المحدد غير موجود.", 404); // (أو Result<bool> في Update و Activate)

            if (!locationStatus.IsActive)
                return Result<int>.Failure("الموقع المحدد معطّل حالياً.", 400);

            if (locationStatus.LocationType != LocationTypes.Branch)
                return Result<int>.Failure("لا يمكن ربط جهاز كاشير بمخزن؛ أجهزة الكاشير تُربط بفروع البيع (BRANCH) فقط.", 400);

            // 3. تجهيز الكيان (Trim يزيل أي مسافات في البداية والنهاية لتطابق قيد CK_RegisterName_Valid)
            DateTime now = _dateTime.Now;

            var register = new Register
            {
                RegisterName = request.RegisterName.Trim(),
                LocationId = request.LocationId,
                IsActive = true,
                CreatedAt = now,
                CreatedBy = _user.UserId,
                LastModified = now,
                UserModified = _user.UserId,
                DeactivatedByUserId = null,
                DeactivatedDate = null
            };

         
                await _registerRepo.AddAsync(register);
                await _registerRepo.SaveChangesAsync();

            return Result<int>.Success(register.RegisterId, 201, "تم إنشاء جهاز الكاشير بنجاح.");
        }
    }
}
