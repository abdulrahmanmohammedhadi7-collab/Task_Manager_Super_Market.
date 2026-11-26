using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class OrderReturn
{
    public int ReturnId { get; set; }
    public string ReturnNumber { get; set; } = null!;
    public Guid IdempotencyKey { get; set; }
    public int OrderId { get; set; }
    public int PeriodId { get; set; }
    public int RefundStatusId { get; set; }
    public decimal RoundingAdjustmentYer { get; set; }
    public DateTime ReturnDate { get; set; }
    public decimal TotalRefundAmount { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; }

    // أعمدة التتبع (Audit)
    public DateTime CreatedAt { get; set; }
    public int CreatedBy { get; set; }
    public DateTime LastModified { get; set; }
    public int UserModified { get; set; }
    public int? DeactivatedByUserId { get; set; }
    public DateTime? DeactivatedDate { get; set; }

    // العلاقات (Navigation Properties)
    public virtual Order Order { get; set; } = null!;
    public virtual Period Period { get; set; } = null!;
    public virtual PaymentStatus RefundStatus { get; set; } = null!;

    public virtual User CreatedByUser { get; set; } = null!;
    public virtual User UserModifiedByUser { get; set; } = null!;
    public virtual User? DeactivatedByUser { get; set; }

    public virtual ICollection<OrderReturnItem> OrderReturnItems { get; set; } = new List<OrderReturnItem>();
    public virtual ICollection<CashTransaction> CashTransactions { get; set; } = new List<CashTransaction>();
    public virtual ICollection<InventoryLog> InventoryLogs { get; set; } = new List<InventoryLog>();
}
