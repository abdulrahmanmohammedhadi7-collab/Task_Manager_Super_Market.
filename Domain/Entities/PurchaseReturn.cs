using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class PurchaseReturn
{
    public int PurchaseReturnId { get; set; }

    public int PurchaseInvoiceId { get; set; }

    public int SupplierId { get; set; }

    public int? PeriodId { get; set; }

    public string ReturnNumber { get; set; } = null!;

    public Guid IdempotencyKey { get; set; }

    public int LocationId { get; set; }

    public decimal TaxAmount { get; set; }

    public int CurrencyId { get; set; }

    public decimal ExchangeRate { get; set; }

    public DateTime ReturnDate { get; set; }

    public decimal TotalCreditAmount { get; set; }

    public bool IsActive { get; set; }

    public string? Notes { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public int? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedDate { get; set; }

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual Currency Currency { get; set; } = null!;

    public virtual User? DeactivatedByUser { get; set; }

    public virtual ICollection<InventoryLog> InventoryLogs { get; set; } = new List<InventoryLog>();

    public virtual Period? Period { get; set; } = null!;

    public virtual PurchaseInvoice PurchaseInvoice { get; set; } = null!;

    public virtual ICollection<PurchaseReturnItem> PurchaseReturnItems { get; set; } = new List<PurchaseReturnItem>();

    public virtual Supplier Supplier { get; set; } = null!;

    public virtual Location Location { get; set; } = null!;

    public virtual User UserModifiedNavigation { get; set; } = null!;
}
