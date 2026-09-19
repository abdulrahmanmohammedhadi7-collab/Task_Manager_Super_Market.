

namespace Application.DTOs
{
    public class TaxRateDto
    {
        public int TaxRateId { get; set; }
        public string ClassName { get; set; } = string.Empty;
        public decimal RatePercentage { get; set; }
        public DateTime EffectiveDate { get; set; }
        public DateTime? EndDate { get; set; } 
        public bool IsCurrent { get; set; } 
        public bool IsActive { get; set; }
    }
}
