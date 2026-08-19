

namespace Application.DTOs
{
    public class CurrentExchangeRateDto
    {
        public int RateId { get; set; }
        public int CurrencyId { get; set; }
        public string CurrencyCode { get; set; } = string.Empty;
        public string CurrencyName { get; set; } = string.Empty;
        public decimal RateToLocal { get; set; }
        public DateTime? EffectiveDate { get; set; }
    }
}
