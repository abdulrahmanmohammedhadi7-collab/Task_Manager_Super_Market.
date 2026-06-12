using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class OrderDetail
{
    public int OrderDetailId { get; set; }

    public int OrderId { get; set; }

    public int? OriginalOrderDetailId { get; set; }

    public int UnitId { get; set; }

    public decimal Quantity { get; set; }

    public decimal DamagedQuantity { get; set; }

    public decimal UnitPrice { get; set; }

    public int CurrencyId { get; set; }

    public decimal ExchangeRate { get; set; }

    public bool IsFreeItem { get; set; }

    public int? PromoId { get; set; }

    public decimal DiscountAmount { get; set; }

    public decimal TaxPercentage { get; set; }

    public decimal? TaxAmountYer { get; set; }

    public decimal? SubTotalBaseYer { get; set; }

    public bool? IsActive { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public int? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedDate { get; set; }

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual Currency Currency { get; set; } = null!;

    public virtual User? DeactivatedByUser { get; set; }

    public virtual ICollection<OrderDetail> InverseOriginalOrderDetail { get; set; } = new List<OrderDetail>();

    public virtual Order Order { get; set; } = null!;

    public virtual ICollection<OrderReturnItem> OrderReturnItems { get; set; } = new List<OrderReturnItem>();

    public virtual OrderDetail? OriginalOrderDetail { get; set; }

    public virtual Promotion? Promo { get; set; }

    public virtual ProductUnit Unit { get; set; } = null!;

    public virtual User UserModifiedNavigation { get; set; } = null!;
}
