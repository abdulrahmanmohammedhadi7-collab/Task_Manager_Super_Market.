using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.DTOs
{
    public class ProductDetailsDto
    {
        public int ProductId { get; set; }
        public string Name { get; set; } = string.Empty;
        public int CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public int? SupplierId { get; set; }
        public string? SupplierName { get; set; }
        public int TaxClassId { get; set; }
        public string TaxClassName { get; set; } = string.Empty;
        public decimal MinStockLevel { get; set; }
        public string? ImagePath { get; set; }
        public bool IsReturnable { get; set; }
        public bool IsQuickItem { get; set; }
        public bool IsActive { get; set; }


        public DateTime? CreatedAt { get; set; } 
        public string? CreatedByUsername { get; set; }
        public DateTime? LastModified { get; set; }
        public string? ModifiedByUsername { get; set; }
        public DateTime? DeactivatedDate { get; set; }
        public string? DeactivatedByUsername { get; set; }

    }
}
