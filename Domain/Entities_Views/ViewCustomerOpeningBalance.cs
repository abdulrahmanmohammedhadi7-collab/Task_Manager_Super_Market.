using System;
using System.Collections.Generic;

namespace Domain.Entities_Views;

public partial class ViewCustomerOpeningBalance
{
    public int CustomerId { get; set; }

    public string Name { get; set; } = null!;

    public decimal OpeningBalanceYer { get; set; }

    public decimal OpeningBalanceSar { get; set; }

    public decimal? TotalOpeningYer { get; set; }
}
