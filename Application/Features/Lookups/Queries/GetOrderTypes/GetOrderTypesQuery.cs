using Application.DTOs.Lookups;
using MediatR;



namespace Application.Features.Lookups.Queries.GetOrderTypes
{
    public sealed record GetOrderTypesQuery() : IRequest<IReadOnlyList<ReferenceItemDto>>;
}
