using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using MediatR;


namespace Application.Features.Locations.Commands.ReactivateLocation
{
    public class ReactivateLocationCommandHandler : IRequestHandler<ReactivateLocationCommand, Result<bool>>
    {
        private readonly ILocationRepository _locationRepo;
        private readonly ICurrentUserService _user;
        private readonly IDateTimeProvider _dateTime;


        public ReactivateLocationCommandHandler(
            ILocationRepository locationRepo,
            ICurrentUserService user,IDateTimeProvider dateTime)
        {
            _locationRepo = locationRepo;
            _user = user;
            _dateTime = dateTime;
        }

        public async Task<Result<bool>> Handle(ReactivateLocationCommand request, CancellationToken cancellationToken)
        {
            if (_user.UserId <= 0)
                return Result<bool>.Failure("المستخدم غير مصرح له.", 403);

            var location = await _locationRepo.GetTrackedAsync(l => l.LocationId == request.LocationId);

            if (location == null)
                return Result<bool>.Failure("الموقع المطلوب غير موجود.", 404);

            if (location.IsActive)
                return Result<bool>.Failure("الموقع مفعّل بالفعل.", 409);

            DateTime now = _dateTime.Now;

            location.IsActive = true;
            location.DeactivatedByUserId = null;
            location.DeactivatedDate = null;
            location.LastModified = now;
            location.UserModified = _user.UserId;

            await _locationRepo.SaveChangesAsync();

            return Result<bool>.Success(true, 200, "تم إعادة تفعيل الموقع بنجاح.");
        }
    }
        }
