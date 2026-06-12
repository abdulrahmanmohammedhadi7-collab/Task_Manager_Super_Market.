using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class OrderReturn
{
    public int ReturnId { get; set; }

    public int OrderId { get; set; }

    public int ReturnedByUserId { get; set; }

    public int PeriodId { get; set; }

    public DateTime ReturnDate { get; set; }

    public decimal TotalRefundAmount { get; set; }

    public bool? IsActive { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public int? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedDate { get; set; }

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual User? DeactivatedByUser { get; set; }

    public virtual ICollection<InventoryLog> InventoryLogs { get; set; } = new List<InventoryLog>();

    public virtual Order Order { get; set; } = null!;

    public virtual ICollection<OrderReturnItem> OrderReturnItems { get; set; } = new List<OrderReturnItem>();

    public virtual Period Period { get; set; } = null!;

    public virtual User ReturnedByUser { get; set; } = null!;

    public virtual User UserModifiedNavigation { get; set; } = null!;
}
