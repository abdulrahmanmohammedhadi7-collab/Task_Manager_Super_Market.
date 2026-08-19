using Application.DTOs;
using MediatR;


namespace Application.Features.FinancialAccounts.Queries.GetAccounts
{
    public sealed record GetAccountsQuery() : IRequest<IReadOnlyList<AccountSummaryDto>>;
}
