using API.Controllers;

namespace API.Requests.Purchase_ٌReturns
{
    public sealed record CreatePurchaseInvoiceRequest(
        Guid IdempotencyKey,
        int InvoiceTypeId,
        int SupplierId,
        int LocationId,
        int CurrencyId,
        decimal? ExchangeRate,
        int? PeriodId,
        string? SupplierInvoiceNo,
        string? Notes,
        IReadOnlyList<CreatePurchaseInvoiceItemRequest> Items,
        IReadOnlyList<CreatePurchasePaymentItemRequest>? Payments = null);

    public sealed record CreatePurchaseInvoiceItemRequest(
        int UnitId,
        decimal Quantity,
        decimal BonusQuantity,
        decimal UnitPrice,
        decimal DiscountAmount,
        decimal TaxPercentage,
        DateOnly? ExpiryDate = null);

    public sealed record CreatePurchasePaymentItemRequest(
        int MethodId,
        int AccountId,
        decimal Amount,
        string? ReferenceNumber = null);
}
