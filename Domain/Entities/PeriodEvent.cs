using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class PeriodEvent
{
    public int EventId { get; set; }

    public int PeriodId { get; set; }

    public int EventTypeId { get; set; }

    public DateTime EventTime { get; set; }

    public string? Note { get; set; }

    public bool? IsActive { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public int? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedDate { get; set; }

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual User? DeactivatedByUser { get; set; }

    public virtual EventType EventType { get; set; } = null!;

    public virtual Period Period { get; set; } = null!;

    public virtual User UserModifiedNavigation { get; set; } = null!;
}
