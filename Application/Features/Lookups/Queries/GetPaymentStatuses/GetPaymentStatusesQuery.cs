using Application.DTOs;
using MediatR;


namespace Application.Features.Lookups.Queries.GetPaymentStatuses
{
    public sealed record GetPaymentStatusesQuery : IRequest<IReadOnlyList<ReferenceItemDto>>;
}
