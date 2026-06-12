using System;
using System.Collections.Generic;

namespace Domain.Entities_Views;

public partial class ViewPurchaseInvoicesCalculated
{
    public int InvoiceId { get; set; }

    public int InvoiceTypeId { get; set; }

    public int PaymentStatusId { get; set; }

    public int SupplierId { get; set; }

    public int UserId { get; set; }

    public int PeriodId { get; set; }

    public int CurrencyId { get; set; }

    public string? SupplierInvoiceNo { get; set; }

    public int? OriginalInvoiceId { get; set; }

    public DateTime InvoiceDate { get; set; }

    public decimal ExchangeRate { get; set; }

    public decimal DiscountAmount { get; set; }

    public decimal TaxAmount { get; set; }

    public decimal TotalAmount { get; set; }

    public decimal TenderedCashYer { get; set; }

    public decimal TenderedCashSar { get; set; }

    public string? Notes { get; set; }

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

    public decimal? TotalAmountBaseYer { get; set; }

    public decimal? CalculatedTotalPaidYer { get; set; }
}
