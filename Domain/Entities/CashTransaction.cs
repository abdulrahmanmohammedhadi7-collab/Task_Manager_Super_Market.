using System;
using System.Collections.Generic;

namespace Domain.Entities
{
    public class CashTransaction
    {
        public int TransactionId { get; set; }

        // 🌟 الارتباطات الأساسية 
        public int? PeriodId { get; set; }
        public int? PaymentBatchId { get; set; } // الإضافة الجديدة (يسمح بالـ Null للعمليات القديمة)
        public Guid? TransferGroupId { get; set; }

        public DateTime TransactionDate { get; set; }
        public string? Notes { get; set; }

        // 🌟 تفاصيل الدفع (التوجيه المالي)
        public int CurrencyId { get; set; }
        public int MethodId { get; set; }
        public int AccountId { get; set; }

        public string? ReferenceNumber { get; set; } 

        // 🌟 المبالغ المالية
        public decimal OriginalAmount { get; set; }
        public decimal ExchangeRateUsed { get; set; }

        // (عمود AmountYER لا يوضع כאن אם كان PERSISTED Computed Column في الداتا بيز، 
        // أو يوضع كـ Property لا تملك Set إذا أردت קراءته רק).
        public decimal AmountYer { get; set; }

        // 🌟 تصنيف الحركة
        public string TransactionType { get; set; } = null!; // SALE, EXPENSE, CHANGE...
        public string CashFlowDirection { get; set; } = null!; // IN, OUT, TRANSFER
        public bool IsIncome { get; set; } // 1 = IN, 0 = OUT

        // ==========================================
        // 🌟 مصادر العملية (The Sources) 
        // (يجب أن يعبأ واحد منها فقط)
        // ==========================================
        public int? SupplierId { get; set; }
        public int? CustomerId { get; set; }
        public int? ExpenseCategoryId { get; set; }
        public int? OrderId { get; set; }
        public int? PurchaseInvoiceId { get; set; }
        public int? OrderReturnId { get; set; }
        public int? PurchaseReturnId { get; set; }
        public int? TransferId { get; set; }

        public bool IsActive { get; set; }

        // أعمدة התتبع (Audit)
        public DateTime CreatedAt { get; set; }
        public int CreatedBy { get; set; }
        public DateTime LastModified { get; set; }
        public int UserModified { get; set; }
        public int? DeactivatedByUserId { get; set; }
        public DateTime? DeactivatedDate { get; set; }

        // ==========================================
        // العلاقات (Navigation Properties)
        // ==========================================
        public virtual Period? Period { get; set; } = null!;
        public virtual PaymentBatch? PaymentBatch { get; set; }
        public virtual Currency Currency { get; set; } = null!;
        public virtual PaymentMethod PaymentMethod { get; set; } = null!;
        public virtual FinancialAccount Account { get; set; } = null!;

        // علاقات المصادر
        public virtual Supplier? Supplier { get; set; }
        public virtual Customer? Customer { get; set; }
        public virtual ExpenseCategory? ExpenseCategory { get; set; }
        public virtual Order? Order { get; set; }
        public virtual PurchaseInvoice? PurchaseInvoice { get; set; } 
        public virtual OrderReturn? OrderReturn { get; set; }
        public virtual PurchaseReturn? PurchaseReturn { get; set; }
        public virtual TransferOrder? TransferOrder { get; set; }

        // التتبع
        public virtual User CreatedByUser { get; set; } = null!;
        public virtual User UserModifiedByUser { get; set; } = null!;
        public virtual User? DeactivatedByUser { get; set; }

        // 🌟 الجدول الجديد الذي يعتمد עלى هذا السند 
        public virtual ICollection<PaymentAllocation> PaymentAllocations { get; set; } = new List<PaymentAllocation>();
    }
}