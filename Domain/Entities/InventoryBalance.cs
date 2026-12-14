using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class InventoryBalance
{
    public int LocationId { get; set; }

    public int ProductId { get; set; }

    public decimal Quantity { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual Location Location { get; set; } = null!;

    public virtual Product Product { get; set; } = null!;

    public virtual User UserModifiedNavigation { get; set; } = null!;
}
