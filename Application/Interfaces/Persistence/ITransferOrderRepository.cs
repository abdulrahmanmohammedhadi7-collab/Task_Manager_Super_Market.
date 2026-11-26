

using Application.DTOs.TransferOrders;
using Application.Interfaces.Models;
using Domain.Entities;

namespace Application.Interfaces.Persistence
{
    public interface ITransferOrderRepository : IGenericRepository<TransferOrder>
    {
        Task<PagedResult<TransferOrderListItemDto>> GetTransferOrdersPagedAsync(
            string? searchTerm,
            int? fromLocationId,
            int? toLocationId,
            int? createdByUserId,
            DateTime? fromDate,
            DateTime? toDate,
            bool? isActive,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default);

        Task<TransferOrderFullDetailsDto?> GetTransferOrderFullDetailsAsync(
            int? transferId,
            string? transferNumber,
            CancellationToken cancellationToken = default);
    }
}
