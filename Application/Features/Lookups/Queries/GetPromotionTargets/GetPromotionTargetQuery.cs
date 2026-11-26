using Application.DTOs.Lookups;
using MediatR;


namespace Application.Features.Lookups.Queries.GetPromotionTargets
{
    public sealed record GetPromotionTargetQuery() : IRequest<IReadOnlyList<ReferenceItemDto>>;

}
