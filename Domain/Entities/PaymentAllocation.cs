

namespace Domain.Entities
{
    public class PaymentAllocation
    {
        public int AllocationID { get; set; }

        // 🌟 مفاتيح الربط במصادر المال
        public int TransactionID { get; set; }
        public int PaymentBatchID { get; set; }

        // 🌟 مفاتيح الربط بالوجهة (الفواتير)
        public int? OrderID { get; set; }
        public int? PurchaseInvoiceID { get; set; }
        public int? OpeningBalanceID { get; set; }

        // 🌟 المبلغ המُخصص
        public decimal AllocatedAmount { get; set; }
        public DateTime AllocationDate { get; set; }

        public string? Notes { get; set; }
        public bool IsActive { get; set; }

        // أعمدة التتبع (Audit)
        public DateTime CreatedAt { get; set; }
        public int CreatedBy { get; set; }
        public DateTime LastModified { get; set; }
        public int UserModified { get; set; }
        public int? DeactivatedByUserID { get; set; }
        public DateTime? DeactivatedDate { get; set; }

        // ==========================================
        // 🌟 العلاقات (Navigation Properties)
        // ==========================================
        public virtual CashTransaction CashTransaction { get; set; } = null!;
        public virtual PaymentBatch PaymentBatch { get; set; } = null!;
        public virtual Order? Order { get; set; }

        public virtual OpeningBalance? OpeningBalance { get; set; }
        public virtual PurchaseInvoice? PurchaseInvoice { get; set; } // فعلها מستقبلاً

        // تتبع المستخدمين
        public virtual User CreatedByUser { get; set; } = null!;
        public virtual User UserModifiedByUser { get; set; } = null!;
        public virtual User? DeactivatedByUser { get; set; }
    }
}
