using Application.Common.Models;
using MediatR;

namespace Application.Features.CashTransactions.Commands.CancelCashTransaction
{
    public sealed record CancelCashTransactionCommand(int TransactionId, string? Reason = null) : IRequest<Result<bool>>;
}
