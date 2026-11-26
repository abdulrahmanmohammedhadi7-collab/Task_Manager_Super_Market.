using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class Register
{
    public int RegisterId { get; set; }

    public string RegisterName { get; set; } = null!;

    public int LocationId { get; set; }

    public bool IsActive { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public int? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedDate { get; set; }

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual User? DeactivatedByUser { get; set; }

    public virtual Location Location { get; set; } = null!;

    public virtual User UserModifiedNavigation { get; set; } = null!;

    public virtual ICollection<Period> Periods { get; set; } = new List<Period>();
}
