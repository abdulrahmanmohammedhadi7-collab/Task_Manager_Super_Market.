using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class InventoryLog
{
    public int LogId { get; set; }

    public int UnitId { get; set; }

    public int UserId { get; set; }

    public int? OrderId { get; set; }

    public int? ReturnId { get; set; }

    public int? PurchaseInvoiceId { get; set; }

    public int? PurchaseReturnId { get; set; }

    public int? TransferId { get; set; }

    public int LocationId { get; set; }

    public decimal ChangeQuantity { get; set; }

    public decimal BalanceAfterChange { get; set; }

    public int ReasonTypeId { get; set; }

    public DateTime LogDate { get; set; }

    public bool? IsActive { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public int? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedDate { get; set; }

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual User? DeactivatedByUser { get; set; }

    public virtual Location Location { get; set; } = null!;

    public virtual Order? Order { get; set; }

    public virtual PurchaseInvoice? PurchaseInvoice { get; set; }

    public virtual PurchaseReturn? PurchaseReturn { get; set; }

    public virtual InventoryReason ReasonType { get; set; } = null!;

    public virtual OrderReturn? Return { get; set; }

    public virtual TransferOrder? Transfer { get; set; }

    public virtual ProductUnit Unit { get; set; } = null!;

    public virtual User User { get; set; } = null!;

    public virtual User UserModifiedNavigation { get; set; } = null!;
}
