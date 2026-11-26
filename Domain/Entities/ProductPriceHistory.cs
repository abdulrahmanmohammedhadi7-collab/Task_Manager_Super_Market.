using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class ProductPriceHistory
{
    public int HistoryId { get; set; }

    public int UnitId { get; set; }

    public decimal EffectivePrice { get; set; }

    public decimal EffectiveCost { get; set; }

    public decimal TaxSnapshot { get; set; }

    public decimal RateSnapshot { get; set; }

    public int CurrencyId { get; set; }

    public bool IsCurrent { get; set; }

    public bool IsActive { get; set; }

    public DateTime ChangeDate { get; set; }

    public DateTime? EndDate { get; set; }

    public int? UserId { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public int? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedDate { get; set; }

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual Currency Currency { get; set; } = null!;

    public virtual User? DeactivatedByUser { get; set; }

    public virtual ProductUnit Unit { get; set; } = null!;

    public virtual User? User { get; set; }

    public virtual User UserModifiedNavigation { get; set; } = null!;
}
