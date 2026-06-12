using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class Customer 
{
    public int CustomerId { get; set; }

    public string Name { get; set; } = null!;

    public string Phone { get; set; } = null!;

    public decimal OpeningBalanceYer { get; set; }

    public decimal OpeningBalanceSar { get; set; }

    public decimal CreditLimitYer { get; set; }

    public decimal CreditLimitSar { get; set; }

    public decimal CurrentBalanceYer { get; set; }

    public decimal CurrentBalanceSar { get; set; }

    public bool IsActive { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public int? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedDate { get; set; }

    public virtual ICollection<CashTransaction> CashTransactions { get; set; } = new List<CashTransaction>();

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual User? DeactivatedByUser { get; set; }

    public virtual ICollection<Order> Orders { get; set; } = new List<Order>();

    public virtual User UserModifiedNavigation { get; set; } = null!;

}
