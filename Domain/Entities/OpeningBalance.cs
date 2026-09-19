
namespace Domain.Entities
{

    public class OpeningBalance
    {
        public int BalanceId { get; set; }

        public int? SupplierId { get; set; }
        public int? CustomerId { get; set; }
        public int CurrencyId { get; set; }

        public decimal Amount { get; set; }

        public bool IsActive { get; set; }

        // Audit Fields
        public DateTime CreatedAt { get; set; }
        public int CreatedBy { get; set; }
        public DateTime? LastModified { get; set; }
        public int UserModified { get; set; }
        public int? DeactivatedByUserId { get; set; }
        public DateTime? DeactivatedDate { get; set; }

        // Navigation Properties
        public virtual Supplier? Supplier { get; set; }
        public virtual Customer? Customer { get; set; }
        public virtual Currency Currency { get; set; } = null!;

        // Audit Navigation Properties
        public virtual User CreatedByNavigation { get; set; } = null!;
        public virtual User UserModifiedNavigation { get; set; } = null!;
        public virtual User? DeactivatedByUser { get; set; }
    }
}
