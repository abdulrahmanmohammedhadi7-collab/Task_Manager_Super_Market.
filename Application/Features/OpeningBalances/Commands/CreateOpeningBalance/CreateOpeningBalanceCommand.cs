using Application.Common.Models;
using MediatR;

namespace Application.Features.OpeningBalances.Commands.CreateOpeningBalance
{
    public sealed record CreateOpeningBalanceCommand(
        int? SupplierId, int? CustomerId, int CurrencyId,
        decimal Amount) : IRequest<Result<int>>;
}
