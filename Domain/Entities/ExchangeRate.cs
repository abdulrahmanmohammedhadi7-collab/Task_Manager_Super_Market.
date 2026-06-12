using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class ExchangeRate
{
    public int RateId { get; set; }

    public int CurrencyId { get; set; }

    public int UserId { get; set; }

    public decimal RateToLocal { get; set; }

    public DateTime? EffectiveDate { get; set; }

    public bool? IsCurrent { get; set; }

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

    public virtual User User { get; set; } = null!;

    public virtual User UserModifiedNavigation { get; set; } = null!;
}
