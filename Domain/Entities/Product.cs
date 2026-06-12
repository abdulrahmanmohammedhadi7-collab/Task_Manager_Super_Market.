using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class Product
{
    public int ProductId { get; set; }

    public string Name { get; set; } = null!;

    public int CategoryId { get; set; }

    public int? SupplierId { get; set; }

    public int BaseCurrencyId { get; set; }

    public int TaxClassId { get; set; }

    public decimal MinStockLevel { get; set; }

    public string? ImagePath { get; set; }

    public bool IsReturnable { get; set; }

    public bool IsQuickItem { get; set; }

    public bool IsActive { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public int? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedDate { get; set; }

    public virtual Currency BaseCurrency { get; set; } = null!;

    public virtual Category? Category { get; set; }

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual User? DeactivatedByUser { get; set; }

    public virtual ICollection<InventoryBalance> InventoryBalances { get; set; } = new List<InventoryBalance>();

    public virtual ICollection<ProductUnit> ProductUnits { get; set; } = new List<ProductUnit>();

    public virtual Supplier? Supplier { get; set; }

    public virtual TaxClass TaxClass { get; set; } = null!;

    public virtual User UserModifiedNavigation { get; set; } = null!;

}
