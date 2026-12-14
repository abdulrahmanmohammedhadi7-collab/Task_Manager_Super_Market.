using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using MediatR;


namespace Application.Features.Locations.Commands.DeactivateLocation
{
    public class DeactivateLocationCommandHandler : IRequestHandler<DeactivateLocationCommand, Result<bool>>
    {
        private readonly ILocationRepository _locationRepo;
        private readonly ICurrentUserService _user;
        private readonly IDateTimeProvider _dateTime;


        public DeactivateLocationCommandHandler(
            ILocationRepository locationRepo,
            ICurrentUserService user,IDateTimeProvider dateTime)
        {
            _locationRepo = locationRepo;
            _user = user;
            _dateTime = dateTime;
        }

        public async Task<Result<bool>> Handle(DeactivateLocationCommand request, CancellationToken cancellationToken)
        {

            if (_user.UserId <= 0)
                return Result<bool>.Failure("المستخدم غير مصرح له.", 403);

            var location = await _locationRepo.GetTrackedAsync(l => l.LocationId == request.LocationId);

            if (location == null)
                return Result<bool>.Failure("الموقع المطلوب غير موجود.", 404);

            if (!location.IsActive)
                return Result<bool>.Failure("الموقع معطّل مسبقاً.", 409);

            // فحص جميع الجداول المتأثرة (Periods, Registers, InventoryBalances, وآخر فرع فعال)
            string? conflictReason = await _locationRepo.GetDeactivationConflictReasonAsync(location.LocationId, cancellationToken);

            if (conflictReason != null)
                return Result<bool>.Failure($"لا يمكن تعطيل الموقع بسبب {conflictReason}", 409);

            DateTime now = _dateTime.Now;

            location.IsActive = false;
            location.DeactivatedByUserId = _user.UserId;
            location.DeactivatedDate = now;
            location.LastModified = now;
            location.UserModified = _user.UserId;

            await _locationRepo.SaveChangesAsync();

            return Result<bool>.Success(true, 200, "تم تعطيل الموقع بنجاح.");
        }
    }
}
