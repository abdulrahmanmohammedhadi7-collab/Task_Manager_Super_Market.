namespace API.Requests.Currencies_ExchangeRate
{
    public sealed record CreateCurrencyRequest(
        string CurrencyCode,
        string CurrencyName,
        string? Symbol,
        decimal? InitialExchangeRate = null);
}
