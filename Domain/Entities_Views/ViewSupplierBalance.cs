using System;
using System.Collections.Generic;

namespace Domain.Entities_Views;

public partial class ViewSupplierBalance
{
    public int SupplierId { get; set; }

    public string Name { get; set; } = null!;

    public decimal CurrentBalanceYer { get; set; }

    public decimal CurrentBalanceSar { get; set; }

    public decimal? TotalBalanceYer { get; set; }
}
