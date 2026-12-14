namespace API.Requests.Currencies_ExchangeRate
{
    public sealed record UpdateCurrencyRequest(
    string CurrencyCode,
    string CurrencyName,
    string? Symbol
);
}
