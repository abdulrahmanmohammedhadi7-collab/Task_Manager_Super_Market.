

namespace Application.DTOs.PurchaseInvoices
{
    public record PurchaseReturnListItemDto(
        int PurchaseReturnId,
        string ReturnNumber,
        DateTime ReturnDate,
        int PurchaseInvoiceId,
        string OriginalInvoiceNumber,
        int SupplierId,
        string SupplierName,
        int LocationId,
        string LocationName,
        string CurrencyCode,
        decimal TotalCreditAmount,
        string CreatedByUsername,
        int ItemsCount,
        bool IsActive
    );
}
