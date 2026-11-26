

namespace Application.DTOs.PaymentBatches
{
    public record PaymentBatchListItemDto(
        int PaymentBatchId,
        string BatchType,           // CUSTOMER_RECEIPT | SUPPLIER_PAYMENT | GENERAL
        DateTime BatchDate,
        int? PeriodId,
        int? CustomerId,
        string? CustomerName,
        int? SupplierId,
        string? SupplierName,
        decimal TotalAmountYER,
        string CreatedByUsername,
        string? Notes,
        bool IsActive
    );
}
