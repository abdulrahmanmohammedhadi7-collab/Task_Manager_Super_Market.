using Application.DTOs.Lookups;
using MediatR;

namespace Application.Features.Lookups.Queries.GetInventoryReasons
{
    public sealed record GetInventoryReasonsQuery(bool? ForSalesReturn = null,bool? ForPurchaseReturn = null
    ) : IRequest<IReadOnlyList<ReferenceItemDto>>;
}
