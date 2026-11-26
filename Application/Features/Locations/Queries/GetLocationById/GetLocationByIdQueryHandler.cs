
using Application.Common.Models;
using Application.DTOs.Periods_Registers_Locations;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;

namespace Application.Features.Locations.Queries.GetLocationById
{
    public class GetLocationByIdQueryHandler: IRequestHandler<GetLocationByIdQuery, Result<LocationDetailsDto>>
    {
        private readonly ILocationRepository _locationRepo;

        public GetLocationByIdQueryHandler(ILocationRepository locationRepo)
        {
            _locationRepo = locationRepo;
        }

        public async Task<Result<LocationDetailsDto>> Handle(GetLocationByIdQuery request,CancellationToken cancellationToken)
        {
            if (request.LocationId <= 0)
                return Result<LocationDetailsDto>.Failure("رقم الموقع غير صالح.", 400);

            var location = await _locationRepo.GetAsync(
                predicate: l => l.LocationId == request.LocationId,
                selector: l => new LocationDetailsDto(
                    l.LocationId,
                    l.LocationName,
                    l.LocationType,
                    l.IsActive,
                    l.Registers.Count(r => r.IsActive),
                    l.InventoryBalances.Any(ib => ib.Quantity != 0m),
                    l.Registers.Any(r => r.Periods.Any(p => !p.IsClosed && p.IsActive)),
                    l.CreatedAt,
                    l.CreatedBy,
                    l.LastModified,
                    l.UserModified,
                    l.DeactivatedByUserId,
                    l.DeactivatedDate
                ));

            if (location == null)
                return Result<LocationDetailsDto>.Failure("الموقع المطلوب غير موجود.", 404);

            return Result<LocationDetailsDto>.Success(location,200,"تم جلب تفاصيل الموقع بنجاح.");
        }
    }
}
