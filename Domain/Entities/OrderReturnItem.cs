using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class OrderReturnItem
{
    public int ReturnItemId { get; set; }
    public int ReturnId { get; set; }
    public int OrderDetailId { get; set; }
    public int ReasonTypeId { get; set; }

    public decimal QuantityReturned { get; set; }
    public decimal ReturnPrice { get; set; }

    // 🌟 الإضافات الجديدة: إجمالي استرداد السطر، وهل عادت للمخزون السليم أم تالفة
    public decimal SubTotalRefundYer { get; set; }

    public decimal DamagedQuantity { get; set; }

    public bool IsActive { get; set; }

    // أعمدة التتبع (Audit)
    public DateTime CreatedAt { get; set; }
    public int CreatedBy { get; set; }
    public DateTime LastModified { get; set; }
    public int UserModified { get; set; }
    public int? DeactivatedByUserId { get; set; }
    public DateTime? DeactivatedDate { get; set; }

    // العلاقات (Navigation Properties)
    public virtual OrderReturn Return { get; set; } = null!;
    public virtual OrderDetail OrderDetail { get; set; } = null!;
    public virtual InventoryReason ReasonType { get; set; } = null!;
    public virtual User? DeactivatedByUser { get; set; }

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual User UserModifiedNavigation { get; set; } = null!;
}
