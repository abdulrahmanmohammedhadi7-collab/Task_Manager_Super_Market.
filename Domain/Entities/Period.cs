using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class Period
{
    public int PeriodId { get; set; }

    public int RegisterId { get; set; }

    public string Name { get; set; } = null!;

    public DateTime StartDate { get; set; }

    public DateTime? ClosedAt { get; set; }

    public int OpenedByUserId { get; set; }

    public int? ClosedByUserId { get; set; }

    public decimal OpeningCashYer { get; set; }

    public decimal OpeningCashSar { get; set; }

    public decimal? ExpectedCashYer { get; set; }

    public decimal? ActualCashYer { get; set; }

    public decimal? DifferenceYer { get; set; }

    public decimal? ExpectedCashSar { get; set; }

    public decimal? ActualCashSar { get; set; }

    public decimal? DifferenceSar { get; set; }

    public string? ClosingNotes { get; set; }

    public bool IsClosed { get; set; }

    public bool? IsActive { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public int? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedDate { get; set; }

    public virtual ICollection<CashTransaction> CashTransactions { get; set; } = new List<CashTransaction>();

    public virtual User? ClosedByUser { get; set; }

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual User? DeactivatedByUser { get; set; }

    public virtual User OpenedByUser { get; set; } = null!;

    public virtual ICollection<OrderReturn> OrderReturns { get; set; } = new List<OrderReturn>();

    public virtual ICollection<Order> Orders { get; set; } = new List<Order>();

    public virtual ICollection<PeriodEvent> PeriodEvents { get; set; } = new List<PeriodEvent>();

    public virtual ICollection<PurchaseInvoice> PurchaseInvoices { get; set; } = new List<PurchaseInvoice>();

    public virtual ICollection<PurchaseReturn> PurchaseReturns { get; set; } = new List<PurchaseReturn>();

    public virtual Register Register { get; set; } = null!;

    public virtual User UserModifiedNavigation { get; set; } = null!;
}
