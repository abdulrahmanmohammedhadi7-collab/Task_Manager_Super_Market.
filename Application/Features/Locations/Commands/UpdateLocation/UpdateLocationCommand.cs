

using Application.Common.Models;
using MediatR;

namespace Application.Features.Locations.Commands.UpdateLocation
{
    public sealed record UpdateLocationCommand(int LocationId,string LocationName,string LocationType) : IRequest<Result<bool>>;
}
