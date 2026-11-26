using Application.DTOs.PurchaseInvoices;
using Domain.Entities;

namespace Application.Interfaces.Services
{
    public interface IPurchaseInventoryService
    {
        Task ApplyInventoryAndCostingAsync(
            PurchaseInvoice invoice,
            IReadOnlyList<ProcessedPurchaseItem> processedItems,
            int locationId,
            int userId,
            DateTime now);
    }
}
