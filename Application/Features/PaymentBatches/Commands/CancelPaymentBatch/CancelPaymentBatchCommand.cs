using Application.Common.Models;
using MediatR;

namespace Application.Features.PaymentBatches.Commands.CancelPaymentBatch
{
    public sealed record CancelPaymentBatchCommand(int PaymentBatchId,string? Reason = null) : IRequest<Result<bool>>;
}
