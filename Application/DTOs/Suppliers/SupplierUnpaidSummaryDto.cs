
namespace Application.DTOs.Suppliers
{
    public record SupplierCurrencyDebtSummaryDto(
        int CurrencyId,
        string CurrencyCode,
        decimal OriginalOpeningBalance,
        decimal RemainingOpeningBalance,
        decimal TotalUnpaidInvoicesDebt,
        decimal TotalNetDebt,
        IReadOnlyList<SupplierUnpaidInvoiceItemDto> UnpaidInvoices
    );
    public record SupplierUnpaidInvoiceItemDto(
       int InvoiceId,
       string InvoiceNumber,
       string? SupplierInvoiceNo,
       DateTime InvoiceDate,
       int LocationId,
       string LocationName,
       int CurrencyId,
       string CurrencyCode,
       decimal ExchangeRate,
       int PaymentStatusId,
       string PaymentStatusName,
       decimal OriginalTotalAmount,
       decimal GrossReturnedAmount,
       decimal NetInvoiceAmount,
       decimal PreviouslyPaidAmount,
       decimal CashRefundedAmount,
       decimal NetPaidAmount,
       decimal RemainingDebtAmount
   );

    public record SupplierUnpaidSummaryDto(
        int SupplierId,
        string SupplierName,
        IReadOnlyList<SupplierCurrencyDebtSummaryDto> Currencies
    );
}
