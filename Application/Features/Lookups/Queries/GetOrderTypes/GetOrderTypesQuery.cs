using Application.DTOs;
using MediatR;



namespace Application.Features.Lookups.Queries.GetOrderTypes
{
    public sealed record GetOrderTypesQuery() : IRequest<IReadOnlyList<ReferenceItemDto>>;
}
