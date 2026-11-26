using Application.Common.Models;
using Application.DTOs.PaymentBatches;
using Application.Interfaces.Persistence;
using MediatR;


namespace Application.Features.PaymentBatches.Queries.GetPaymentBatchDetails
{
    public class GetPaymentBatchDetailsQueryHandler
        : IRequestHandler<GetPaymentBatchDetailsQuery, Result<PaymentBatchFullDetailsDto>>
    {
        private readonly IPaymentBatchRepository _repo;
        public GetPaymentBatchDetailsQueryHandler(IPaymentBatchRepository repo) => _repo = repo;

        public async Task<Result<PaymentBatchFullDetailsDto>> Handle(
            GetPaymentBatchDetailsQuery request, CancellationToken cancellationToken)
        {
            if (request.PaymentBatchId <= 0)
                return Result<PaymentBatchFullDetailsDto>.Failure("رقم السند غير صالح.", 400);

            var details = await _repo.GetPaymentBatchDetailsByIdAsync(request.PaymentBatchId, cancellationToken);
            if (details == null)
                return Result<PaymentBatchFullDetailsDto>.Failure("سند السداد المطلوب غير موجود.", 404);

            return Result<PaymentBatchFullDetailsDto>.Success(details, 200, "تم جلب تفاصيل سند السداد بنجاح.");
        }
    }
}
