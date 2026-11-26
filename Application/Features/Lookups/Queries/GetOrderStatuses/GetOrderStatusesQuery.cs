using Application.DTOs.Lookups;
using MediatR;


namespace Application.Features.Lookups.Queries.GetOrderStatuses
{
    public sealed class GetOrderStatusesQuery() : IRequest<IReadOnlyList<ReferenceItemDto>>;
    
}
