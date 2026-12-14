using Application.Common.Models;
using Application.DTOs.Lookups;
using MediatR;


namespace Application.Features.Lookups.Queries.GetPaymentStatuses
{
    public sealed record GetPaymentStatusesQuery : IRequest<Result<IReadOnlyList<ReferenceItemDto>>>;
}
