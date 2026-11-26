

using Application.Common.Models;
using Application.DTOs.Periods_Registers_Locations;
using MediatR;

namespace Application.Features.Locations.Queries.GetLocations
{
    public sealed record GetLocationsQuery() : IRequest<Result<IReadOnlyList<LocationListItemDto>>>;
}
