

namespace Application.DTOs
{
    public record ExchangeRateHistoryDto(
      int RateId,
      int CurrencyId,
      string CurrencyCode,
      string CurrencyName,
      decimal RateToLocal,
      DateTime? EffectiveDate,
      bool IsCurrent,
      string CreatedByUsername
  );
}
