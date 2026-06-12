using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.DTOs
{
    public class SupplierBalanceDto
    {
        public int SupplierId { get; init; }
        public string Name { get; init; } = string.Empty;
        public decimal CurrentBalanceYER { get; init; }
        public decimal CurrentBalanceSAR { get; init; }
        public decimal? TotalBalanceYER { get; init; }
    }
}
