using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class TransferDetail
{
    public int TransferDetailId { get; set; }

    public int TransferId { get; set; }

    public int UnitId { get; set; }

    public decimal Quantity { get; set; }

    public decimal PiecesPerUnitSnapshot { get; set; }

    public decimal UnitCostSnapshot { get; set; }

    public bool IsActive { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public int? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedDate { get; set; }

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual User? DeactivatedByUser { get; set; }

    public virtual TransferOrder Transfer { get; set; } = null!;

    public virtual ProductUnit Unit { get; set; } = null!;

    public virtual User UserModifiedNavigation { get; set; } = null!;
}
