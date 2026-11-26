using System;
using System.Collections.Generic;

namespace Domain.Entities_Views;

public partial class ViewInventoryValuation
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = null!;
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = null!;
    public decimal MinStockLevel { get; set; }
    public decimal TotalBaseQuantity { get; set; }
    public int BaseUnitId { get; set; }
    public string UnitName { get; set; } = null!;
    public string Barcode { get; set; } = null!;
    public decimal BaseSalePrice { get; set; }
    public int CurrencyId { get; set; }
    public decimal ExchangeRateUsed { get; set; }
    public decimal BaseUnitCostYER { get; set; }
    public decimal TotalCostValueYER { get; set; }
    public decimal TotalValue { get; set; }
}
