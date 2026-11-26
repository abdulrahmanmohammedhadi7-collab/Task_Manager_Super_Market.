using Application.Common.Models;
using MediatR;


namespace Application.Features.Locations.Commands.ReactivateLocation
{
    public sealed record ReactivateLocationCommand(int LocationId) : IRequest<Result<bool>>;
}
