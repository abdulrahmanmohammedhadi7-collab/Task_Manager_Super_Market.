using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class Promotion
{
    public int PromoId { get; set; }

    public string PromoName { get; set; } = null!;

    public int PromoTypeId { get; set; }

    public int TargetId { get; set; }

    public int Priority { get; set; }

    public DateTime StartDate { get; set; }

    public DateTime EndDate { get; set; }

    public bool IsActive { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public int? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedDate { get; set; }

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual User? DeactivatedByUser { get; set; }

    public virtual PromoType PromoType { get; set; } = null!;

    public virtual PromotionTarget Target { get; set; } = null!;

    public virtual User UserModifiedNavigation { get; set; } = null!;

    public virtual ICollection<OrderDetail> OrderDetails { get; set; } = new List<OrderDetail>();

    public virtual ICollection<PromotionItem> PromotionItems { get; set; } = new List<PromotionItem>();

    public virtual ICollection<PromotionRule> PromotionRules { get; set; } = new List<PromotionRule>();


}
