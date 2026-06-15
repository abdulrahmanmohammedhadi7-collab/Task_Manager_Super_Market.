using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.DTOs
{
    public class ExchangeRateHistoryDto
    {
        public int RateId { get; set; }
        public int CurrencyId { get; set; }
        public string CurrencyCode { get; set; } = string.Empty;
        public string CurrencyName { get; set; } = string.Empty;
        public decimal RateToLocal { get; set; } 
        public DateTime? EffectiveDate { get; set; }
        public bool IsCurrent { get; set; }
        public string CreatedByUsername { get; set; } = string.Empty; 
    }
}
