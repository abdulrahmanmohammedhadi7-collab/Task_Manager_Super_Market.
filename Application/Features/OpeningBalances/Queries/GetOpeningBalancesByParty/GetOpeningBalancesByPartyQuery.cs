using Application.Common.Models;
using Application.DTOs.OpeningBalances;
using MediatR;


namespace Application.Features.OpeningBalances.Queries.GetOpeningBalancesByParty
{
    public sealed record GetOpeningBalancesByPartyQuery(
        int? CustomerId = null,
        int? SupplierId = null,
        bool? IsActive = true
    ) : IRequest<Result<IReadOnlyList<OpeningBalanceItemDto>>>;
}
