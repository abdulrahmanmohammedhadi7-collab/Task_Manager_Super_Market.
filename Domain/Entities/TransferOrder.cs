using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class TransferOrder
{
    public int TransferId { get; set; }

    public int FromLocationId { get; set; }

    public int ToLocationId { get; set; }

    public string TransferNumber { get; set; } = null!;

    public Guid IdempotencyKey { get; set; }

    public DateTime TransferDate { get; set; }

    public string? Notes { get; set; }

    public bool? IsActive { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public int? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedDate { get; set; }

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual User? DeactivatedByUser { get; set; }

    public virtual Location FromLocation { get; set; } = null!;

    public virtual ICollection<InventoryLog> InventoryLogs { get; set; } = new List<InventoryLog>();

    public virtual Location ToLocation { get; set; } = null!;

    public virtual ICollection<TransferDetail> TransferDetails { get; set; } = new List<TransferDetail>();

    public virtual User UserModifiedNavigation { get; set; } = null!;
}
