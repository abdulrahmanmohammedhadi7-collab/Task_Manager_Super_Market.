using System;
using System.Collections.Generic;

namespace Domain.Entities_Views;

public partial class ViewCustomerCreditStatus
{
    public int CustomerId { get; set; }

    public string Name { get; set; } = null!;

    public decimal CreditLimitYer { get; set; }

    public decimal CreditLimitSar { get; set; }

    public decimal? TotalLimitYer { get; set; }
}
