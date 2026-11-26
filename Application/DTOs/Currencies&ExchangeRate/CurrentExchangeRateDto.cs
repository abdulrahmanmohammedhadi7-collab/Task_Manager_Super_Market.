

namespace Application.DTOs
{
    public record CurrentExchangeRateDto(
      int RateId,
      int CurrencyId,
      string CurrencyCode,
      string CurrencyName,
      decimal RateToLocal,
      DateTime? EffectiveDate
  );
}
