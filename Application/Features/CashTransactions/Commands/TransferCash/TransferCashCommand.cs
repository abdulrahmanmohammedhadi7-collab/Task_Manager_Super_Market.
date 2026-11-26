using Application.Common.Models;
using MediatR;


namespace Application.Features.CashTransactions.Commands.TransferCash
{
    public sealed record TransferCashCommand(
        int FromAccountId,
        int ToAccountId,
        int MethodId,
        int CurrencyId,
        decimal OriginalAmount,
        decimal? ExchangeRate,
        int? PeriodId,                  // إلزامي إذا كان FromAccountId == 1 أو ToAccountId == 1
        string? ReferenceNumber = null,
        string? Notes = null
    ) : IRequest<Result<Guid>>;         // يرجع TransferGroupId الذي يربط طرفي القيد
}
