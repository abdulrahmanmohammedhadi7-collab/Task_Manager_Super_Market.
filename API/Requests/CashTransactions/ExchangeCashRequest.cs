namespace API.Requests.CashTransactions
{

    public sealed record ExchangeCashRequest(
        int FromAccountId,
        int ToAccountId,
        int MethodId,
        int FromCurrencyId,
        decimal FromAmount,
        int ToCurrencyId,
        decimal ToAmount,
        int? PeriodId = null,
        string? ReferenceNumber = null,
        string? Notes = null
    );
}
