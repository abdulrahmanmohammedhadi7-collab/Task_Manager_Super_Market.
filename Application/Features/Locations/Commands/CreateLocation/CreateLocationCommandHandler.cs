using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;

namespace Application.Features.Locations.Commands.CreateLocation
{
    public class CreateLocationCommandHandler : IRequestHandler<CreateLocationCommand, Result<int>>
    {
        private readonly IGenericRepository<Location> _locationRepo;
        private readonly ICurrentUserService _user;
        private readonly IDateTimeProvider _dateTime;


        public CreateLocationCommandHandler(
            IGenericRepository<Location> locationRepo,
            ICurrentUserService user,IDateTimeProvider dateTime)
        {
            _locationRepo = locationRepo;
            _user = user;
            _dateTime = dateTime;
        }

        public async Task<Result<int>> Handle(CreateLocationCommand request, CancellationToken cancellationToken)
        {
            if (_user.UserId <= 0)
                return Result<int>.Failure("المستخدم غير مصرح له.", 401);

            DateTime now = _dateTime.Now;

            var location = new Location
            {
                LocationName = request.LocationName.Trim(),
                LocationType = request.LocationType.Trim().ToUpperInvariant(),
                IsActive = true,
                CreatedAt = now,
                CreatedBy = _user.UserId,
                LastModified = now,
                UserModified = _user.UserId,
                DeactivatedByUserId = null,
                DeactivatedDate = null
            };

                await _locationRepo.AddAsync(location);
                await _locationRepo.SaveChangesAsync();
         

            return Result<int>.Success(location.LocationId, 201, "تم إنشاء الموقع بنجاح.");
        }
    }
}
