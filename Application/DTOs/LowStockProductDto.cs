using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.DTOs
{
    public class LowStockProductDto
    {
        public int ProductId { get; set; }
        public string? Name { get; set; }
        public decimal MinStockLevel { get; set; }
        public decimal CurrentTotalQuantity { get; set; }
    }
}
