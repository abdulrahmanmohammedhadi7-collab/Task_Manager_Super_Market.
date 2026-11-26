using Application.DTOs.PaymentBatches;
using Application.Interfaces.Models;
using Domain.Entities;

namespace Application.Interfaces.Persistence
{
    public interface IPaymentBatchRepository : IGenericRepository<PaymentBatch>
    {
        Task<PagedResult<PaymentBatchListItemDto>> GetPaymentBatchesPagedAsync(
            string? batchType,
            int? customerId,
            int? supplierId,
            int? periodId,
            DateTime? fromDate,
            DateTime? toDate,
            bool? isActive,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default);

        Task<PaymentBatchFullDetailsDto?> GetPaymentBatchDetailsByIdAsync(
            int paymentBatchId,
            CancellationToken cancellationToken = default);
    }
}
