

using Application.Common.Models;
using MediatR;

namespace Application.Features.Locations.Commands.DeactivateLocation
{
    public sealed record DeactivateLocationCommand(int LocationId) : IRequest<Result<bool>>;
}
