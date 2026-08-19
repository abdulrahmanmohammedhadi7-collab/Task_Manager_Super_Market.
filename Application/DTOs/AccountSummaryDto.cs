
namespace Application.DTOs
{
    public class AccountSummaryDto
    {
        public int AccountId { get; set; }
        public string AccountName { get; set; } = string.Empty;
        public string AccountTypeName { get; set; } = string.Empty; // جلبناه מן הـ Join
        public string CurrencyCode { get; set; } = string.Empty;    // جلبناه מן הـ Join
        public decimal CurrentBalance { get; set; }
        public bool IsActive { get; set; }
    }
}
