using Application.Common.Models;
using Application.DTOs.Periods_Registers_Locations;
using MediatR;


namespace Application.Features.Locations.Queries.GetLocationById
{
    public sealed record GetLocationByIdQuery(int LocationId) : IRequest<Result<LocationDetailsDto>>;
}
