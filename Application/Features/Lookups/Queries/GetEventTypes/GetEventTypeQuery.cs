using Application.DTOs;
using MediatR;


namespace Application.Features.Lookups.Queries.GetEventTypes
{
    public sealed record GetEventTypeQuery() : IRequest<IReadOnlyList<ReferenceItemDto>>;
}
