namespace API.Requests.Currencies
{
    public record AddExchangeRateRequest(
      int CurrencyId,
      decimal RateToLocal
  );
}
