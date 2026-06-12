using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class FinancialAccount
{
    public int AccountId { get; set; }

    public string AccountName { get; set; } = null!;

    public int AccountTypeId { get; set; }

    public int BaseCurrencyId { get; set; }

    public decimal CurrentBalance { get; set; }

    public bool? IsActive { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public int? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedDate { get; set; }

    public virtual AccountType AccountType { get; set; } = null!;

    public virtual Currency BaseCurrency { get; set; } = null!;

    public virtual ICollection<CashTransaction> CashTransactions { get; set; } = new List<CashTransaction>();

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual User? DeactivatedByUser { get; set; }

    public virtual User UserModifiedNavigation { get; set; } = null!;
}
