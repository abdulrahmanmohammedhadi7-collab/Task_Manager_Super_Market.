

namespace Domain.Entities_Views
{
    public class ViewCustomerFullDetails
    {
        public int CustomerId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public bool IsActive { get; set; }

        // الأرصدة والحد الائتماني
        public decimal OpeningBalance { get; set; }
        public decimal RemainingOpeningBalance { get; set; }
        public decimal TotalCreditSales { get; set; }
        public decimal TotalPayments { get; set; }
        public decimal NetBalance { get; set; }
        public decimal CreditLimit { get; set; }

        // بيانات التدقيق (Audit)
        public DateTime? CreatedAt { get; set; }
        public int CreatedBy { get; set; }
        public DateTime? LastModified { get; set; }
        public int UserModified { get; set; }
        public int? DeactivatedByUserId { get; set; }
        public DateTime? DeactivatedDate { get; set; }
    }
}
