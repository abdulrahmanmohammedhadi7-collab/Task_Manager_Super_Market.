using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.DTOs
{
    public class CustomerDetailsDto
    {
        public int CustomerId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public bool IsActive { get; set; }

        public decimal CurrentBalanceYER { get; set; }
        public decimal CurrentBalanceSAR { get; set; }


        public decimal OpeningBalanceYer { get; set; }
        public decimal OpeningBalanceSar { get; set; }

        public decimal CreditLimitYer { get; set; }
        public decimal CreditLimitSar { get; set; }

        public DateTime? CreatedAt { get; set; }
        public int CreatedBy { get; set; }

        public DateTime? LastModified { get; set; }
        public int UserModified { get; set; }

        public int? DeactivatedByUserId { get; set; }
        public DateTime? DeactivatedDate { get; set; }

    }
}
