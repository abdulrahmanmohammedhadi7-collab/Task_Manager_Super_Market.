using Application.Common.Models;
using MediatR;

namespace Application.Features.CashTransactions.Commands.RecordCapitalMovement
{
    public sealed record RecordCapitalMovementCommand(
        int AccountId,
        int MethodId,
        int CurrencyId,
        decimal OriginalAmount,
        decimal? ExchangeRate,
        bool IsDeposit,                 // true = إيداع رأس مال (IN)، false = مسحوبات مالك (OUT)
        int? PeriodId,
        string? ReferenceNumber = null,
        string Notes = ""
    ) : IRequest<Result<int>>;
}
