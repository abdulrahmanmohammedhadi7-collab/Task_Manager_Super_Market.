

namespace Application.DTOs.PurchaseInvoices
{
    public record PurchaseReturnFullDetailsDto(
        int PurchaseReturnId,
        string ReturnNumber,
        DateTime ReturnDate,
        int PurchaseInvoiceId,
        string OriginalInvoiceNumber,
        DateTime OriginalInvoiceDate,
        int SupplierId,
        string SupplierName,
        string? SupplierPhone,
        int LocationId,
        string LocationName,
        int? PeriodId,
        int CurrencyId,
        string CurrencyCode,
        decimal ExchangeRate,
        string CreatedByUsername,
        decimal TaxAmount,
        decimal TotalCreditAmount,
        decimal CashRefundedFromSupplier,
        decimal DeductedFromSupplierDebt,
        string? Notes,
        bool IsActive,
        IReadOnlyList<PurchaseReturnItemDetailsDto> Items,
        IReadOnlyList<PurchaseReturnCashRefundDto> CashRefunds
    );


    public record PurchaseReturnCashRefundDto(
        int TransactionId,
        string MethodName,
        string AccountName,
        string CurrencyCode,
        decimal OriginalAmount,
        decimal AmountYER,
        DateTime TransactionDate,
        string? ReferenceNumber
    );

    public record PurchaseReturnItemDetailsDto(
    int PurchaseReturnItemId,
    int DetailId,
    int UnitId,
    string UnitName,
    string Barcode,
    int ProductId,
    string ProductName,
    decimal QuantityReturned,
    decimal PiecesPerUnitSnapshot,
    int ReasonTypeId,
    string ReasonCode,
    string? ReasonDescription,
    decimal ReturnPrice,
    decimal SubTotalRefundOriginal,
    decimal SubTotalRefundYER
);
}
