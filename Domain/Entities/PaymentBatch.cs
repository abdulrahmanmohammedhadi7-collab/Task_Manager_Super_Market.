

namespace Domain.Entities
{
    public class PaymentBatch
    {
        public int PaymentBatchID { get; set; }

        // 🌟 مفاتيح الربط
        public int? PeriodID { get; set; }
        public int? CustomerID { get; set; }

        public int? SupplierId { get; set; }
        public Guid IdempotencyKey { get; set; }

        // 🌟 بيانات الحزمة
        public DateTime BatchDate { get; set; }
        public string BatchType { get; set; } = null!; // ('CUSTOMER_RECEIPT', 'SUPPLIER_PAYMENT', 'GENERAL')
        public string? Notes { get; set; }
        public bool IsActive { get; set; }

        // 🌟 أعمدة التتبع (Audit)
        public DateTime CreatedAt { get; set; }
        public int CreatedBy { get; set; }
        public DateTime LastModified { get; set; }
        public int UserModified { get; set; }
        public int? DeactivatedByUserID { get; set; }
        public DateTime? DeactivatedDate { get; set; }

        // ==========================================
        // 🌟 العلاقات (Navigation Properties)
        // ==========================================
        public virtual Period? Period { get; set; } = null!;
        public virtual User User { get; set; } = null!;
        public virtual Customer? Customer { get; set; }

        // علاقات التتبع
        public virtual User CreatedByUser { get; set; } = null!;
        public virtual User UserModifiedByUser { get; set; } = null!;
        public virtual User? DeactivatedByUser { get; set; }
        public virtual Supplier? Supplier { get; set; }

        // 🌟 الجداول الابنة التي تعتمد على هذه الحزمة
        public virtual ICollection<CashTransaction> CashTransactions { get; set; } = new List<CashTransaction>();
        public virtual ICollection<PaymentAllocation> PaymentAllocations { get; set; } = new List<PaymentAllocation>();
    }
}
