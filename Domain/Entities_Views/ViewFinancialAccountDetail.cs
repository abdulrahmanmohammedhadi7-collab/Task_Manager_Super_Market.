

namespace Domain.Entities_Views
{
    public class ViewFinancialAccountDetail
    {
        public int AccountId { get; set; }
        public string AccountName { get; set; } = null!;
        public int AccountTypeId { get; set; }
        public string AccountTypeName { get; set; } = null!;
        public int BaseCurrencyId { get; set; }
        public string CurrencyCode { get; set; } = null!;
        public bool IsSystem { get; set; }
        public bool IsActive { get; set; }

        public DateTime CreatedAt { get; set; }
        public int CreatedBy { get; set; }
        public DateTime LastModified { get; set; }
        public int UserModified { get; set; }
        public int? DeactivatedByUserId { get; set; }
        public DateTime? DeactivatedDate { get; set; }

        // الأرصدة المحسوبة لحظياً من جدول الصندوق
        public decimal TotalIn { get; set; }
        public decimal TotalOut { get; set; }
        public decimal NetBalance { get; set; }
    }
}
