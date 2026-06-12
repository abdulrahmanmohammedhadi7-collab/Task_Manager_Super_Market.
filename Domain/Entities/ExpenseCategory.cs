using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class ExpenseCategory
{
    public int ExpenseCategoryId { get; set; }

    public string Name { get; set; } = null!;

    public int? ParentCategoryId { get; set; }

    public bool? IsTaxDeductible { get; set; }

    public bool? IsActive { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public int? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedDate { get; set; }

    public virtual ICollection<CashTransaction> CashTransactions { get; set; } = new List<CashTransaction>();

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual User? DeactivatedByUser { get; set; }

    public virtual ICollection<ExpenseCategory> InverseParentCategory { get; set; } = new List<ExpenseCategory>();

    public virtual ExpenseCategory? ParentCategory { get; set; }

    public virtual User UserModifiedNavigation { get; set; } = null!;
}
