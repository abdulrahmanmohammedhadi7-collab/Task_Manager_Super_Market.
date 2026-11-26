

using Application.DTOs.PurchaseInvoices;
using Application.Interfaces.Models;
using Domain.Entities;

namespace Application.Interfaces.Persistence
{
    public interface IPurchaseInvoiceRepository : IGenericRepository<PurchaseInvoice>
    {
        Task<PagedResult<PurchaseInvoiceListItemDto>> GetPurchaseInvoicesPagedAsync(
            string? searchTerm,
            int? supplierId,
            int? locationId,
            int? currencyId,
            int? paymentStatusId,
            DateTime? fromDate,
            DateTime? toDate,
            bool? isActive,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default);

        Task<PurchaseInvoiceFullDetailsDto?> GetPurchaseInvoiceFullDetailsAsync(
            int? invoiceId,
            string? invoiceNumber,
            CancellationToken cancellationToken = default);

        Task<PagedResult<PurchaseReturnListItemDto>> GetPurchaseReturnsPagedAsync(
        string? searchTerm,
        int? purchaseInvoiceId,
        int? supplierId,
        int? locationId,
        DateTime? fromDate,
        DateTime? toDate,
        bool? isActive,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);

        Task<PurchaseReturnFullDetailsDto?> GetPurchaseReturnFullDetailsAsync(
            int? purchaseReturnId,
            string? returnNumber,
            CancellationToken cancellationToken = default);
    }
}
