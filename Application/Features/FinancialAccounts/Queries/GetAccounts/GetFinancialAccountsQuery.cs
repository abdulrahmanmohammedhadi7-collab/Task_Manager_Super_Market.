using Application.Common.Models;
using Application.DTOs.FinancialAccounts;
using MediatR;


namespace Application.Features.FinancialAccounts.Queries.GetAccounts
{
    public sealed record GetFinancialAccountsQuery(bool? IsActive = null, int? AccountTypeId = null)
        : IRequest<Result<IReadOnlyList<FinancialAccountDetailsDto>>>;
}
