namespace API.Requests.CashTransactions
{
    public sealed record RecordCapitalRequest(
        int AccountId, int MethodId, int CurrencyId, decimal OriginalAmount,
        decimal? ExchangeRate, bool IsDeposit, int? PeriodId,
        string? ReferenceNumber = null, string Notes = "");

}
