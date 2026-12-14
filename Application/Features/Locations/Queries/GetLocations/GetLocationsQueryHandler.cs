using Application.Common.Models;
using Application.DTOs.Periods_Registers_Locations;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;


namespace Application.Features.Locations.Queries.GetLocations
{
    public class GetLocationsQueryHandler: IRequestHandler<GetLocationsQuery, Result<IReadOnlyList<LocationListItemDto>>>
    {
        private readonly ILocationRepository _locationRepo;

        public GetLocationsQueryHandler(ILocationRepository locationRepo)
        {
            _locationRepo = locationRepo;
        }

        public async Task<Result<IReadOnlyList<LocationListItemDto>>> Handle(GetLocationsQuery request,CancellationToken cancellationToken)
        {
            var locations = await _locationRepo.GetAllAsync(
                selector: l => new LocationListItemDto(
                    l.LocationId,
                    l.LocationName,
                    l.LocationType,
                    l.IsActive,
                    l.Registers.Count(r => r.IsActive),
                    l.InventoryBalances.Any(ib => ib.Quantity != 0m)
                ),

                // تطبيق الفلترة عند إرسال IsActive
                predicate: l => !request.IsActive.HasValue ||
                                l.IsActive == request.IsActive.Value,

                orderBy: q => q.OrderBy(l => l.LocationType)
                               .ThenBy(l => l.LocationName));

            return Result<IReadOnlyList<LocationListItemDto>>.Success(locations,200, "تم جلب قائمة المواقع بنجاح.");
        }
    }
}
