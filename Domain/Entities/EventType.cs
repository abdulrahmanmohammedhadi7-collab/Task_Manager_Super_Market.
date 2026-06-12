using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class EventType
{
    public int EventTypeId { get; set; }

    public string Code { get; set; } = null!;

    public string? Description { get; set; }

    public bool? IsActive { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public int? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedDate { get; set; }

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual User? DeactivatedByUser { get; set; }

    public virtual ICollection<PeriodEvent> PeriodEvents { get; set; } = new List<PeriodEvent>();

    public virtual User UserModifiedNavigation { get; set; } = null!;
}
