

namespace Domain.Entities
{
    public class PromotionItem
    {
        public int PromoItemID { get; set; }
        public int PromoID { get; set; }

        public int? CategoryID { get; set; }
        public int? ProductID { get; set; }

        public bool IsActive { get; set; }

        public DateTime CreatedAt { get; set; }
        public int CreatedBy { get; set; }
        public DateTime LastModified { get; set; }
        public int UserModified { get; set; }
        public int? DeactivatedByUserID { get; set; }
        public DateTime? DeactivatedDate { get; set; }

        // العلاقات
        public virtual Promotion Promotion { get; set; } = null!;
        public virtual Category? Category { get; set; }
        public virtual Product? Product { get; set; }

        public virtual User CreatedByUser { get; set; } = null!;
        public virtual User UserModifiedByUser { get; set; } = null!;
        public virtual User? DeactivatedByUser { get; set; }
    }
}
