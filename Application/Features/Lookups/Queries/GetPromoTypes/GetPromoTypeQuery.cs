using Application.DTOs;
using MediatR;


namespace Application.Features.Lookups.Queries.GetPromoTypes
{
    public sealed record GetPromoTypeQuery() : IRequest<IReadOnlyList<ReferenceItemDto>>;
}
