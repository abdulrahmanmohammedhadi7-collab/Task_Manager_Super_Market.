using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class OrderDetail
{
    public int OrderDetailId { get; set; }

    public int OrderId { get; set; }

    public int? OriginalOrderDetailId { get; set; }

    public int UnitId { get; set; }

    public decimal PiecesPerUnitSnapshot { get; set; }

    public int CurrencyId { get; set; }

    public int TaxClassId { get; set; }

    public int? PromoId { get; set; }

    public decimal Quantity { get; set; }

    public decimal UnitPrice { get; set; }

    public decimal UnitCostSnapshot { get; set; }

    public decimal ExchangeRate { get; set; }

    public bool IsFreeItem { get; set; }

    public decimal DiscountAmount { get; set; }

    public string TaxTypeSnapshot { get; set; } = null!;// 'PERCENTAGE', 'FIXED', 'EXEMPT'

    public decimal TaxValueSnapshot { get; set; }

    public bool IsReturnableSnapshot { get; set; } = true;

    public decimal TaxAmountYer { get; set; }

    public decimal SubTotalBaseYer { get; set; }

    public decimal ProfitAmountYER { get; set; }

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

    public virtual Order Order { get; set; } = null!;

    public virtual OrderDetail? OriginalOrderDetail { get; set; }

    public virtual Promotion? Promo { get; set; }

    public virtual ProductUnit Unit { get; set; } = null!;

    public virtual TaxClass TaxClass { get; set; } = null!;

    public virtual User UserModifiedNavigation { get; set; } = null!;

    public virtual ICollection<OrderDetail> InverseOriginalOrderDetail { get; set; } = new List<OrderDetail>();

    public virtual ICollection<OrderReturnItem> OrderReturnItems { get; set; } = new List<OrderReturnItem>();

   
}
