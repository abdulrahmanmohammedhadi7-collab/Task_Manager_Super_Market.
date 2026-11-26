namespace API.Requests.Suppliers
{
    public sealed record SupplierPaymentLineRequest(int MethodId, int AccountId, decimal Amount, string? ReferenceNumber = null);

    public sealed record CreateSupplierPaymentRequest(
        Guid IdempotencyKey,
        int? PeriodId,
        int CurrencyId,
        decimal? ExchangeRate,
        string? Notes,
        IReadOnlyList<SupplierPaymentLineRequest> Payments,
        IReadOnlyList<int>? SpecificInvoiceIdsToPay = null
    );
}
