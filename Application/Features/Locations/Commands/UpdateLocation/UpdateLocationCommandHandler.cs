using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;


namespace Application.Features.Locations.Commands.UpdateLocation
{
    public class UpdateLocationCommandHandler : IRequestHandler<UpdateLocationCommand, Result<bool>>
    {
        private readonly ILocationRepository _locationRepo;
        private readonly IGenericRepository<Register> _registerRepo;
        private readonly IPeriodRepository _periodRepo;
        private readonly ICurrentUserService _user;
        private readonly IDateTimeProvider _dateTime;


        public UpdateLocationCommandHandler(
           ILocationRepository locationRepo,
            IGenericRepository<Register> registerRepo,
            IPeriodRepository periodRepo,
            ICurrentUserService user,IDateTimeProvider dateTime)
        {
            _locationRepo = locationRepo;
            _registerRepo = registerRepo;
            _periodRepo = periodRepo;
            _user = user;
            _dateTime = dateTime;
        }

        public async Task<Result<bool>> Handle(UpdateLocationCommand request, CancellationToken cancellationToken)
        {


            if (_user.UserId <= 0)
                return Result<bool>.Failure("المستخدم غير مصرح له.", 401);

            var location = await _locationRepo.GetTrackedAsync(l => l.LocationId == request.LocationId);

            if (location == null)
                return Result<bool>.Failure("الموقع المطلوب غير موجود.", 404);

            if (!location.IsActive)
                return Result<bool>.Failure("لا يمكن تعديل بيانات موقع معطّل. يرجى تفعيله أولاً.", 400);

            string normalizedType = request.LocationType.Trim().ToUpperInvariant();

            // حماية الروابط والتاريخ عند التحويل من فرع بيع (BRANCH) إلى مخزن (WAREHOUSE)
            if (location.LocationType == LocationTypes.Branch && normalizedType == LocationTypes.Warehouse)
            {
                bool hasAnyRegisters = await _registerRepo.AnyAsync(
                    r => r.LocationId == location.LocationId);

                if (hasAnyRegisters)
                {
                    return Result<bool>.Failure(
                        "لا يمكن تحويل الفرع إلى مخزن لوجود أجهزة كاشير (فعالة أو سابقة) مرتبطة به.", 409);
                }

                bool hasAnyPeriods = await _periodRepo.AnyAsync(
                    p => p.Register.LocationId == location.LocationId);

                if (hasAnyPeriods)
                {
                    return Result<bool>.Failure(
                        "لا يمكن تحويل الفرع إلى مخزن لوجود ورديات ومبيعات تاريخية مرتبطة به؛ لحفظ دقة التقارير، أنشئ سجلاً جديداً للمخزن.", 409);
                }

                bool hasAnotherActiveBranch = await _locationRepo.AnyAsync(
                    l => l.LocationId != location.LocationId && l.IsActive && l.LocationType == LocationTypes.Branch);

                if (!hasAnotherActiveBranch)
                {
                    return Result<bool>.Failure(
                        "لا يمكن تحويل آخر فرع بيع فعال إلى مخزن؛ يجب أن يبقى فرع بيع واحد فعال على الأقل في النظام.", 409);
                }
            }

            // حماية التاريخ عند التحويل العكسي من مخزن (WAREHOUSE) إلى فرع بيع (BRANCH)
            if (location.LocationType == LocationTypes.Warehouse && normalizedType == LocationTypes.Branch)
            {
                bool hasWarehouseHistory = await _locationRepo.HasWarehouseHistoryAsync(location.LocationId, cancellationToken);

                if (hasWarehouseHistory)
                {
                    return Result<bool>.Failure(
                        "لا يمكن تحويل المخزن إلى فرع بيع لوجود أرصدة أو حركات مخزنية أو تحويلات مرتبطة به. أنشئ سجلاً جديداً لفرع البيع.", 409);
                }
            }

            location.LocationName = request.LocationName.Trim();
            location.LocationType = normalizedType;
            location.LastModified = _dateTime.Now;
            location.UserModified = _user.UserId;

            await _locationRepo.SaveChangesAsync();
        
            return Result<bool>.Success(true, 200, "تم تعديل بيانات الموقع بنجاح.");
        }
    }
}
