using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class Order
{
    public int OrderId { get; set; }

    public string ReceiptNumber { get; set; } = null!;

    public int? OriginalOrderId { get; set; }

    public int? CustomerId { get; set; }

    public int? UserId { get; set; }

    public int? PeriodId { get; set; }

    public int OrderTypeId { get; set; }

    public int OrderStatusId { get; set; }

    public int PaymentStatusId { get; set; }

    public DateTime? OrderDate { get; set; }

    public decimal ExchangeRateUsed { get; set; }

    public int DebtCurrencyId { get; set; }

    public decimal DiscountAmount { get; set; }

    public decimal TaxAmount { get; set; }

    public decimal TotalAmountYer { get; set; }

    public decimal TenderedCashYer { get; set; }

    public decimal TenderedCashSar { get; set; }

    public decimal? TotalPaidYer { get; set; }

    public decimal? ReturnedChangeYer { get; set; }

    public decimal? RemainingAmountYer { get; set; }

    public bool? IsActive { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public int? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedDate { get; set; }

    public virtual ICollection<CashTransaction> CashTransactions { get; set; } = new List<CashTransaction>();

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual Customer? Customer { get; set; }

    public virtual User? DeactivatedByUser { get; set; }

    public virtual Currency DebtCurrency { get; set; } = null!;

    public virtual ICollection<InventoryLog> InventoryLogs { get; set; } = new List<InventoryLog>();

    public virtual ICollection<Order> InverseOriginalOrder { get; set; } = new List<Order>();

    public virtual ICollection<OrderDetail> OrderDetails { get; set; } = new List<OrderDetail>();

    public virtual ICollection<OrderReturn> OrderReturns { get; set; } = new List<OrderReturn>();

    public virtual OrderStatus OrderStatus { get; set; } = null!;

    public virtual OrderType OrderType { get; set; } = null!;

    public virtual Order? OriginalOrder { get; set; }

    public virtual PaymentStatus PaymentStatus { get; set; } = null!;

    public virtual Period? Period { get; set; }

    public virtual User? User { get; set; }

    public virtual User UserModifiedNavigation { get; set; } = null!;
}
