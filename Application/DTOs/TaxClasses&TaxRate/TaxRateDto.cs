

namespace Application.DTOs
{
    public record TaxRateDto(
     int TaxRateId,
     string ClassName,
     decimal RatePercentage,
     DateTime EffectiveDate,
     DateTime? EndDate,
     bool IsCurrent,
     bool IsActive
 );
}
