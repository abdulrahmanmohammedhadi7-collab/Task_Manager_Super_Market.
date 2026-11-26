

namespace Application.DTOs.PurchaseInvoices
{

    public record PurchaseInvoiceFullDetailsDto(
        int InvoiceId,
        string InvoiceNumber,
        string? SupplierInvoiceNo,
        DateTime InvoiceDate,
        int InvoiceTypeId,
        string InvoiceTypeName,
        int SupplierId,
        string SupplierName,
        string? SupplierPhone,
        int LocationId,
        string LocationName,
        int? PeriodId,
        int CurrencyId,
        string CurrencyCode,
        decimal ExchangeRate,
        int PaymentStatusId,
        string PaymentStatusName,
        string CreatedByUsername,
        decimal TotalAmount,
        decimal DiscountAmount,
        decimal TaxAmount,
        decimal TotalReturnedAmount,
        decimal NetInvoiceAmount,
        decimal NetPaidAmount,
        decimal RemainingDebtAmount,
        string? Notes,
        bool IsActive,
        IReadOnlyList<PurchaseInvoiceDetailItemDto> Items,
        IReadOnlyList<PurchaseInvoicePaymentDto> Payments
    );


    public record PurchaseInvoiceDetailItemDto(
        int DetailId,
        int UnitId,
        string UnitName,
        string Barcode,
        int ProductId,
        string ProductName,
        decimal PiecesPerUnitSnapshot,
        decimal Quantity,
        decimal BonusQuantity,
        decimal PreviouslyReturnedQty,
        decimal RemainingReturnableQty,
        decimal UnitPrice,
        decimal DiscountAmount,
        decimal TaxPercentage,
        DateOnly? ExpiryDate,
        decimal TaxAmountOriginal,
        decimal SubTotalOriginal,
        decimal TaxAmountYER,
        decimal SubTotalBaseYER,
        decimal EffectiveUnitCostYER
    );


    public record PurchaseInvoicePaymentDto(
        int AllocationId,
        int TransactionId,
        string MethodName,
        string AccountName,
        string CurrencyCode,
        decimal OriginalAmount,
        decimal ExchangeRateUsed,
        decimal AllocatedAmount,
        DateTime AllocationDate,
        string? ReferenceNumber
    );
}
