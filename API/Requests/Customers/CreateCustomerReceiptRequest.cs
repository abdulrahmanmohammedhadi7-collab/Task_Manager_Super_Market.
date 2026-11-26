namespace API.Requests.Customer;

// 🌟 الأب (Request) كـ record
public record CreateCustomerReceiptRequest(
    Guid IdempotencyKey,
    int PeriodId,
    string? Notes,
    List<ReceiptPaymentRequest> Payments,
    List<int>? SpecificInvoiceIdsToPay
);

// 🌟 الابن (Request) كـ record أيضاً
public record ReceiptPaymentRequest(
    int MethodId,
    int AccountId,
    int CurrencyId,
    decimal Amount,
    string? ReferenceNumber
);