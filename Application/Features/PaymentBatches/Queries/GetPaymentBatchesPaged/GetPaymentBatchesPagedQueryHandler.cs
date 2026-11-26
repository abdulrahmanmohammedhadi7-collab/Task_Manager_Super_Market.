using Application.Common.Models;
using Application.DTOs.PaymentBatches;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using MediatR;


namespace Application.Features.PaymentBatches.Queries.GetPaymentBatchesPaged
{

    public class GetPaymentBatchesPagedQueryHandler
        : IRequestHandler<GetPaymentBatchesPagedQuery, Result<PagedResult<PaymentBatchListItemDto>>>
    {
        private readonly IPaymentBatchRepository _repo;
        public GetPaymentBatchesPagedQueryHandler(IPaymentBatchRepository repo) => _repo = repo;

        public async Task<Result<PagedResult<PaymentBatchListItemDto>>> Handle(
            GetPaymentBatchesPagedQuery request, CancellationToken cancellationToken)
        {
            if (request.FromDate.HasValue && request.ToDate.HasValue && request.FromDate.Value.Date > request.ToDate.Value.Date)
                return Result<PagedResult<PaymentBatchListItemDto>>.Failure("تاريخ البداية يجب أن يكون قبل أو يساوي تاريخ النهاية.", 400);

            var paged = await _repo.GetPaymentBatchesPagedAsync(
                request.BatchType, request.CustomerId, request.SupplierId, request.PeriodId,
                request.FromDate, request.ToDate, request.IsActive,
                request.PageNumber, request.PageSize, cancellationToken);

            return Result<PagedResult<PaymentBatchListItemDto>>.Success(paged, 200, "تم جلب سجل سندات القبض والصرف بنجاح.");
        }
    }
}
