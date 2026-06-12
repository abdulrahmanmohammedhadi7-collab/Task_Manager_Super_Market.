using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class CashTransaction
{
    public int TransactionId { get; set; }

    public int PeriodId { get; set; }

    public int UserId { get; set; }

    public int CurrencyId { get; set; }

    public int MethodId { get; set; }

    public int AccountId { get; set; }

    public int? SupplierId { get; set; }

    public int? CustomerId { get; set; }

    public int? ExpenseCategoryId { get; set; }

    public int? OrderId { get; set; }

    public string TransactionType { get; set; } = null!;

    public bool IsIncome { get; set; }

    public decimal OriginalAmount { get; set; }

    public decimal ExchangeRateUsed { get; set; }

    public decimal? AmountYer { get; set; }

    public string? TransferReference { get; set; }

    public DateTime? TransactionDate { get; set; }

    public string? Notes { get; set; }

    public bool? IsActive { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public int? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedDate { get; set; }

    public virtual FinancialAccount Account { get; set; } = null!;

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual Currency Currency { get; set; } = null!;

    public virtual Customer? Customer { get; set; }

    public virtual User? DeactivatedByUser { get; set; }

    public virtual ExpenseCategory? ExpenseCategory { get; set; }

    public virtual PaymentMethod Method { get; set; } = null!;

    public virtual Order? Order { get; set; }

    public virtual Period Period { get; set; } = null!;

    public virtual Supplier? Supplier { get; set; }

    public virtual User User { get; set; } = null!;

    public virtual User UserModifiedNavigation { get; set; } = null!;
}
