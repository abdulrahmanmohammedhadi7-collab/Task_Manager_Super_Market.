namespace API.Requests.CashTransactions
{
    public sealed record TransferCashRequest(
        int FromAccountId, int ToAccountId, int MethodId, int CurrencyId,
        decimal OriginalAmount, decimal? ExchangeRate, int? PeriodId,
        string? ReferenceNumber = null, string? Notes = null);

}
