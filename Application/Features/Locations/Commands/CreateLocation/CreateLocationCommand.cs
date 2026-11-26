using Application.Common.Models;
using MediatR;

namespace Application.Features.Locations.Commands.CreateLocation
{
    public sealed record CreateLocationCommand(string LocationName,string LocationType) : IRequest<Result<int>>;
}
