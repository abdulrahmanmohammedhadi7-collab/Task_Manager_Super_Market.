using System;
using System.Collections.Generic;

namespace Domain.Entities_Views;

public partial class ViewCustomerBalance
{
    public int CustomerId { get; set; }

    public string Name { get; set; } = null!;

    public decimal CurrentBalanceYer { get; set; }

    public decimal CurrentBalanceSar { get; set; }

    public decimal? TotalBalanceYer { get; set; }
}
