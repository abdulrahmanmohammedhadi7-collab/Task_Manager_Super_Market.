

namespace Domain.Entities_Views
{
    public class ViewSupplierFullDetails
    {
        // Master Data
        public int SupplierID { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public string? Notes { get; set; }
        public bool IsActive { get; set; }
        public int DefaultCurrencyID { get; set; }
        public string DefaultCurrencyName { get; set; } = string.Empty;
        public decimal RemainingOpeningBalance { get; set; }

        // Audit Data
        public DateTime CreatedAt { get; set; }
        public int CreatedBy { get; set; }
        public DateTime? LastModified { get; set; }
        public int UserModified { get; set; }
        public int? DeactivatedByUserID { get; set; }
        public DateTime? DeactivatedDate { get; set; }

        // Financial Data
        public int CurrencyID { get; set; }
        public string CurrencyCode { get; set; } = string.Empty;
        public string? Symbol { get; set; }
        public decimal OpeningBalance { get; set; }
        public decimal TotalPurchases { get; set; }
        public decimal TotalPayments { get; set; }
        public decimal NetBalance { get; set; } // 🌟 الصافي جاهز من SQL!
    }
}
