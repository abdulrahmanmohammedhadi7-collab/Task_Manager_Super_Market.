using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class PurchaseReturnItem
{
    public int PurchaseReturnItemId { get; set; }

    public int PurchaseReturnId { get; set; }

    public int DetailId { get; set; }

    public int ReasonTypeId { get; set; }

    public decimal QuantityReturned { get; set; }

    public decimal ReturnPrice { get; set; }

    public decimal PiecesPerUnitSnapshot { get; set; }

    public decimal SubTotalRefundOriginal { get; set; }

    public decimal SubTotalRefundYer { get; set; }

    public bool IsActive { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public int? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedDate { get; set; }

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual User? DeactivatedByUser { get; set; }

    public virtual PurchaseInvoiceDetail Detail { get; set; } = null!;

    public virtual PurchaseReturn PurchaseReturn { get; set; } = null!;

    public virtual InventoryReason ReasonType { get; set; } = null!;

    public virtual User UserModifiedNavigation { get; set; } = null!;
}
