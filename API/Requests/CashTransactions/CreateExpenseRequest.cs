namespace API.Requests.CashTransactions
{
    public sealed record CreateExpenseRequest(
        int ExpenseCategoryId, int AccountId, int MethodId, int CurrencyId,
        decimal OriginalAmount, decimal? ExchangeRate, int? PeriodId,
        string? ReferenceNumber = null, string? Notes = null);
}
