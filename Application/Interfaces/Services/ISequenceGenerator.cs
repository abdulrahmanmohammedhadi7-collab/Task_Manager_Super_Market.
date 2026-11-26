namespace Application.Interfaces.Services
{
    public interface ISequenceGenerator
    {
        // دالة لجلب رقم الفاتورة التالي وتنسيقه
        Task<string> GetNextReceiptNumberAsync(CancellationToken cancellationToken);

        Task<string> GetNextReturnReceiptNumberAsync(CancellationToken cancellationToken = default);

        Task<string> GetNextTransferNumberAsync(CancellationToken cancellationToken = default);

        Task<string> GetNextPurchaseInvoiceNumberAsync(CancellationToken cancellationToken = default);

        Task<string> GetNextPurchaseReturnNumberAsync(CancellationToken cancellationToken = default);
    }
}
