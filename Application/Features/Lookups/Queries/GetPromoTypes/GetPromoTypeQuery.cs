using Application.Common.Models;
using Application.DTOs.Lookups;
using MediatR;


namespace Application.Features.Lookups.Queries.GetPromoTypes
{
    public sealed record GetPromoTypeQuery() : IRequest<Result<IReadOnlyList<ReferenceItemDto>>>;
}
