using Application.Common.Models;
using Application.DTOs.PaymentBatches;
using MediatR;

namespace Application.Features.PaymentBatches.Queries.GetPaymentBatchDetails
{
    public sealed record GetPaymentBatchDetailsQuery(int PaymentBatchId) : IRequest<Result<PaymentBatchFullDetailsDto>>;
}
