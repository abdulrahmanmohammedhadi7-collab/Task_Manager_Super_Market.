namespace API.Requests.Purchase_ٌReturns
{
    public sealed record CreatePurchaseReturnItemRequest(
        int DetailId,
        int ReasonTypeId,
        decimal QuantityReturned);

    public sealed record CreatePurchaseReturnRequest(
        Guid IdempotencyKey,
        int PurchaseInvoiceId,
        int? LocationId,
        int? PeriodId,
        int? CashRefundAccountId,
        int? CashRefundMethodId,
        string? CashRefundReferenceNumber,
        string? Notes,
        IReadOnlyList<CreatePurchaseReturnItemRequest> Items);

}
