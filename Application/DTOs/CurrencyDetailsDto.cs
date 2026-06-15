using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.DTOs
{

    public class CurrencyDetailsDto
    {
        public int CurrencyId { get; set; }
        public string CurrencyCode { get; set; } = string.Empty;
        public string CurrencyName { get; set; } = string.Empty;
        public string Symbol { get; set; } = string.Empty;
        public bool IsBase { get; set; }
        public bool IsActive { get; set; }

        public DateTime? CreatedAt { get; set; }
        public int CreatedBy { get; set; }
        public DateTime? LastModified { get; set; }
        public int UserModified { get; set; }
        public int? DeactivatedByUserId { get; set; }
        public DateTime? DeactivatedDate { get; set; }
    }
}
