using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class ProductUnit 
{
    public int UnitId { get; set; }

    public int ProductId { get; set; }

    public string UnitName { get; set; } = null!;

    public string Barcode { get; set; } = null!;

    public decimal PiecesPerUnit { get; set; }

    public int CurrencyId { get; set; }

    public decimal SalePrice { get; set; }

    public bool IsActive { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public int? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedDate { get; set; }

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual Currency Currency { get; set; } = null!;

    public virtual User? DeactivatedByUser { get; set; }

    public virtual Product Product { get; set; } = null!;


    public virtual ICollection<InventoryLog> InventoryLogs { get; set; } = new List<InventoryLog>();
    public virtual ICollection<OrderDetail> OrderDetails { get; set; } = new List<OrderDetail>();
    public virtual ICollection<ProductPriceHistory> ProductPriceHistories { get; set; }= new List<ProductPriceHistory>();
    public virtual ICollection<PurchaseInvoiceDetail> PurchaseInvoiceDetails { get; set; } = new List<PurchaseInvoiceDetail>();
    public virtual ICollection<TransferDetail> TransferDetails { get; set; } = new List<TransferDetail>();

    public virtual User UserModifiedNavigation { get; set; } = null!;

}
