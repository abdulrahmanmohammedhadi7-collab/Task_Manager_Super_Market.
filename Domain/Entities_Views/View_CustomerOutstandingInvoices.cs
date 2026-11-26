

namespace Domain.Entities_Views
{
    public class View_CustomerOutstandingInvoices
    {

        public int OrderID { get; set; }
        public string ReceiptNumber { get; set; } = null!;
        public DateTime OrderDate { get; set; }
        public int CustomerID { get; set; }
        public int PeriodID { get; set; }
        public int PaymentStatusID { get; set; }
        public string PaymentStatusName { get; set; } = null!;

        // المبالغ المالية 
        public decimal OriginalTotalAmountYER { get; set; }
        public decimal GrossReturnedAmountYER { get; set; } // 👈 تغيّر الاسم ليطابق SQL
        public decimal CashRefundedAmountYER { get; set; }  // 👈 تغيّر الاسم
        public decimal PreviouslyPaidAmountYER { get; set; }
        public decimal NetOrderAmountYER { get; set; }

        // 🌟 العمود الجديد الذي أضفناه في الـ View
        public decimal NetPaidAmountYER { get; set; }
        public int LocationID { get; set; }
        public string LocationName { get; set; } = null!;
        public decimal RemainingDebtYER { get; set; }
    }
}
