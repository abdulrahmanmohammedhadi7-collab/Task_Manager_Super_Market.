

namespace Application.DTOs.PaymentBatches
{
    public record PaymentBatchFullDetailsDto(
        int PaymentBatchId,
        string BatchType,
        DateTime BatchDate,
        int? PeriodId,
        int? CustomerId,
        string? CustomerName,
        int? SupplierId,
        string? SupplierName,
        string CreatedByUsername,
        string? Notes,
        bool IsActive,
        decimal TotalAmountYER,
        IReadOnlyList<PaymentBatchTransactionItemDto> Transactions,
        IReadOnlyList<PaymentBatchAllocationItemDto> Allocations
    );


    public record PaymentBatchTransactionItemDto(
        int TransactionId,
        string MethodName,
        string AccountName,
        string CurrencyCode,
        decimal OriginalAmount,
        decimal ExchangeRateUsed,
        decimal AmountYER,
        string CashFlowDirection,
        string TransactionType,
        string? ReferenceNumber
    );


    public record PaymentBatchAllocationItemDto(
        int AllocationId,
        int TransactionId,
        string TargetType,          // ORDER | PURCHASE_INVOICE | OPENING_BALANCE
        int TargetId,
        string TargetReference,     // رقم الفاتورة (INV-... / PUR-...) أو "رصيد افتتاحي"
        decimal AllocatedAmount,
        DateTime AllocationDate
    );
}
