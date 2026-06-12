using System;
using System.Collections.Generic;

namespace Domain.Entities_Views;

public partial class ViewInventoryValuation
{
    public int ProductId { get; set; }

    public string ProductName { get; set; } = null!;

    public decimal? TotalBaseQuantity { get; set; }

    public string UnitName { get; set; } = null!;

    public decimal BaseSalePrice { get; set; }

    public int CurrencyId { get; set; }

    public decimal? TotalValue { get; set; }
}
