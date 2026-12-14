namespace Application.DTOs.Reports.OperationalReports;

public sealed record AuditEventItemDto(
    string Category,               // CANCELLED_ORDER, ORDER_RETURN, CANCELLED_CASH, CANCELLED_BATCH, CANCELLED_PURCHASE
    int DocumentId,
    string ReferenceNumber,
    DateTime EventDate,
    decimal AmountYER,
    bool IsActive,
    int? ActorUserId,
    string? ActorUsername,
    string? CreatedByUsername,
    int? LocationId,
    string? Notes
);

public sealed record UserAuditActivitySummaryDto(
    int UserId,
    string Username,
    int EventsCount,
    decimal TotalAmountYER
);

public sealed record AuditVoidsAndReturnsReportDto(
    DateTime FromDate,
    DateTime ToDate,
    int? LocationId,
    int? UserId,
    string CategoryFilter,
    int CancelledOrdersCount,
    decimal CancelledOrdersAmountYER,
    int OrderReturnsCount,
    decimal OrderReturnsAmountYER,
    int CancelledCashTransactionsCount,
    decimal CancelledCashTransactionsAmountYER,
    int CancelledPaymentBatchesCount,
    int CancelledPurchaseInvoicesCount,
    decimal CancelledPurchaseInvoicesAmountYER,
    IReadOnlyList<UserAuditActivitySummaryDto> TopUsersByActivity,
    IReadOnlyList<AuditEventItemDto> Events
);