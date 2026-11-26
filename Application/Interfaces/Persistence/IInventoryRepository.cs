

using Application.DTOs.Inventory;
using Application.Interfaces.Models;

namespace Application.Interfaces.Persistence
{
    public interface IInventoryRepository
    {
        Task<PagedResult<InventoryBalanceItemDto>> GetInventoryBalancesPagedAsync(
            string? searchTerm,
            int? locationId,
            int? categoryId,
            bool onlyLowStock,
            bool? onlyInStock,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default);

        Task<InventoryValuationReportDto> GetInventoryValuationPagedAsync(
            string? searchTerm,
            int? categoryId,
            bool onlyLowStock,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default);

        Task<PagedResult<InventoryLogItemDto>> GetInventoryLogsPagedAsync(
            int? productId,
            int? unitId,
            int? locationId,
            int? reasonTypeId,
            DateTime? fromDate,
            DateTime? toDate,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default);
    }
}
