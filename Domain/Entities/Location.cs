using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class Location
{
    public int LocationId { get; set; }

    public string LocationName { get; set; } = null!;

    public string LocationType { get; set; } = null!;

    public bool IsActive { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public int? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedDate { get; set; }

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual User? DeactivatedByUser { get; set; }

    public virtual ICollection<InventoryBalance> InventoryBalances { get; set; } = new List<InventoryBalance>();

    public virtual ICollection<InventoryLog> InventoryLogs { get; set; } = new List<InventoryLog>();

    public virtual ICollection<Register> Registers { get; set; } = new List<Register>();

    public virtual ICollection<TransferOrder> TransferOrderFromLocations { get; set; } = new List<TransferOrder>();

    public virtual ICollection<TransferOrder> TransferOrderToLocations { get; set; } = new List<TransferOrder>();

    public virtual User UserModifiedNavigation { get; set; } = null!;
}
