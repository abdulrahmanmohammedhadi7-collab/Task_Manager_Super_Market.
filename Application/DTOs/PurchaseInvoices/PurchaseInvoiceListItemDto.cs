

namespace Application.DTOs.PurchaseInvoices
{
    public record PurchaseInvoiceListItemDto(
        int InvoiceId,
        string InvoiceNumber,
        string? SupplierInvoiceNo,
        DateTime InvoiceDate,
        int SupplierId,
        string SupplierName,
        int LocationId,
        string LocationName,
        int CurrencyId,
        string CurrencyCode,
        decimal ExchangeRate,
        int PaymentStatusId,
        string PaymentStatusName,
        decimal TotalAmount,
        decimal DiscountAmount,
        decimal TaxAmount,
        int ItemsCount,
        bool HasReturns,
        bool IsActive
    );
}
