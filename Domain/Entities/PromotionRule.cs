using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class PromotionRule
{
    public int RuleId { get; set; }

    public int PromoId { get; set; }

    public string RuleType { get; set; } = null!;

    public decimal ThresholdValue { get; set; }

    public decimal RewardValue { get; set; }

    public bool? IsActive { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public int? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedDate { get; set; }

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual User? DeactivatedByUser { get; set; }

    public virtual Promotion Promo { get; set; } = null!;

    public virtual User UserModifiedNavigation { get; set; } = null!;
}
