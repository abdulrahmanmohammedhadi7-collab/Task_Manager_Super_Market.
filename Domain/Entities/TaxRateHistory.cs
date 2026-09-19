using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class TaxRateHistory
{
    public int TaxRateId { get; set; }

    public int TaxClassId { get; set; }

    public decimal RatePercentage { get; set; }

    public DateTime EffectiveDate { get; set; }

    public DateTime? EndDate { get; set; }

    public bool IsCurrent { get; set; }

    public bool IsActive { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public int? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedDate { get; set; }

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual User? DeactivatedByUser { get; set; }

    public virtual TaxClass TaxClass { get; set; } = null!;

    public virtual User UserModifiedNavigation { get; set; } = null!;
}
