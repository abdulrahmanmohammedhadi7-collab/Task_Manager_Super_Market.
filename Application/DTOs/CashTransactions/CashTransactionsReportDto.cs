

using Application.Interfaces.Models;

namespace Application.DTOs.CashTransactions
{
    public record CashTransactionsReportDto(
        decimal TotalInYER,
        decimal TotalOutYER,
        decimal NetFlowYER,
        PagedResult<CashTransactionListItemDto> PagedTransactions
    );


    public record CashTransactionListItemDto(
        int TransactionId,
        DateTime TransactionDate,
        int AccountId,
        string AccountName,
        int MethodId,
        string MethodName,
        int CurrencyId,
        string CurrencyCode,
        decimal OriginalAmount,
        decimal ExchangeRateUsed,
        decimal AmountYER,
        string TransactionType,
        string CashFlowDirection,
        bool IsIncome,
        int? PeriodId,
        int? ExpenseCategoryId,
        string? ExpenseCategoryName,
        string? ReferenceNumber,
        Guid? TransferGroupId,
        string? Notes,
        string CreatedByUsername,
        bool IsActive
    );
}
