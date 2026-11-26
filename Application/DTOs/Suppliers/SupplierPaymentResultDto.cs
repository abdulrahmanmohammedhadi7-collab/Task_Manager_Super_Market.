

namespace Application.DTOs.Suppliers
{
    public record SupplierPaymentResultDto(
        int PaymentBatchId,
        int SupplierId,
        int CurrencyId,
        string CurrencyCode,
        decimal TotalPaidAmount,
        decimal TotalPaidAmountYER,
        decimal AllocatedToOpeningBalance,
        decimal AllocatedToInvoices,
        int PaidInvoicesCount
    );
}
