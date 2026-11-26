using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class PurchaseInvoiceDetail
{
    public int DetailId { get; set; }

    public int InvoiceId { get; set; }

    public int UnitId { get; set; }

    public decimal Quantity { get; set; }

    public decimal BonusQuantity { get; set; }

    public decimal UnitPrice { get; set; }

    public decimal DiscountAmount { get; set; }

    public DateOnly? ExpiryDate { get; set; }

    public decimal TaxPercentage { get; set; }

    public decimal TaxAmountYer { get; set; }

    public decimal SubTotalBaseYer { get; set; }

    public decimal PiecesPerUnitSnapshot { get; set; }

    public decimal TaxAmountOriginal { get; set; }

    public decimal SubTotalOriginal { get; set; }

    public decimal EffectiveUnitCostYer { get; set; }

    public bool IsActive { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public int? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedDate { get; set; }

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual User? DeactivatedByUser { get; set; }

    public virtual PurchaseInvoice Invoice { get; set; } = null!;

    public virtual ICollection<PurchaseReturnItem> PurchaseReturnItems { get; set; } = new List<PurchaseReturnItem>();

    public virtual ProductUnit Unit { get; set; } = null!;

    public virtual User UserModifiedNavigation { get; set; } = null!;
}
