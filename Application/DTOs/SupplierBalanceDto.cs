using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.DTOs
{
    public class SupplierBalanceDto
    {
        public int CurrencyId { get; set; }
        public string CurrencyCode { get; set; } = string.Empty; 
        public string? Symbol { get; set; }   

        public decimal OpeningBalance { get; set; }  
        public decimal TotalPurchases { get; set; }  
        public decimal TotalPayments { get; set; }
        public decimal NetBalance { get; set; }
    }
}
