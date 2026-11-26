using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class PurchaseInvoice
{
    public int InvoiceId { get; set; }

    public string InvoiceNumber { get; set; } = null!;

    public Guid IdempotencyKey { get; set; }

    public int LocationId { get; set; }

    public int InvoiceTypeId { get; set; }

    public int PaymentStatusId { get; set; }

    public int SupplierId { get; set; }

    public int? PeriodId { get; set; }

    public int CurrencyId { get; set; }

    public string? SupplierInvoiceNo { get; set; }

    public DateTime InvoiceDate { get; set; }

    public decimal ExchangeRate { get; set; }

    public decimal DiscountAmount { get; set; }

    public decimal TaxAmount { get; set; }

    public decimal TotalAmount { get; set; }

    public string? Notes { get; set; }

    public bool IsActive { get; set; }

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

    public virtual PurchaseInvoiceType InvoiceType { get; set; } = null!;

    public virtual PaymentStatus PaymentStatus { get; set; } = null!;

    public virtual Period? Period { get; set; } = null!;

    public virtual ICollection<PurchaseInvoiceDetail> PurchaseInvoiceDetails { get; set; } = new List<PurchaseInvoiceDetail>();

    public virtual ICollection<PurchaseReturn> PurchaseReturns { get; set; } = new List<PurchaseReturn>();

    public virtual Supplier Supplier { get; set; } = null!;

    public virtual Location Location { get; set; } = null!;

    public virtual User UserModifiedNavigation { get; set; } = null!;
}
