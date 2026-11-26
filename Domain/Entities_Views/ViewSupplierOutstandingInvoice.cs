

namespace Domain.Entities_Views
{
    public class ViewSupplierOutstandingInvoice
    {
        public int InvoiceID { get; set; }
        public string InvoiceNumber { get; set; } = null!;
        public string? SupplierInvoiceNo { get; set; }
        public DateTime InvoiceDate { get; set; }
        public int SupplierID { get; set; }
        public string SupplierName { get; set; } = null!;
        public int LocationID { get; set; }
        public string LocationName { get; set; } = null!;
        public int CurrencyID { get; set; }
        public string CurrencyCode { get; set; } = null!;
        public decimal ExchangeRate { get; set; }
        public int PaymentStatusID { get; set; }
        public string PaymentStatusName { get; set; } = null!;
        public decimal OriginalTotalAmount { get; set; }
        public decimal GrossReturnedAmount { get; set; }
        public decimal CashRefundedAmount { get; set; }
        public decimal PreviouslyPaidAmount { get; set; }
        public decimal NetInvoiceAmount { get; set; }
        public decimal NetPaidAmount { get; set; }
        public decimal RemainingDebtAmount { get; set; }
    }
}
