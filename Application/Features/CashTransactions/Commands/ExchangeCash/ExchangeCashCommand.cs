using Application.Common.Models;
using MediatR;


namespace Application.Features.CashTransactions.Commands.ExchangeCash
{
    public sealed record ExchangeCashCommand(
    int FromAccountId,
    int ToAccountId,
    int MethodId,
    int FromCurrencyId,
    decimal FromAmount,
    int ToCurrencyId,
    decimal ToAmount,
    int? PeriodId = null,
    string? ReferenceNumber = null,
    string? Notes = null
) : IRequest<Result<Guid>>;
}
