using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.DTOs.Reports.StatementsReport
{
    public sealed record AccountStatementLineDto(
        int TransactionId,
        DateTime TransactionDate,
        string TransactionType,
        string CashFlowDirection,
        string PaymentMethodName,
        string CurrencyCode,
        decimal OriginalAmount,
        decimal ExchangeRateUsed,
        decimal InYER,
        decimal OutYER,
        decimal RunningBalanceYER,
        decimal InAccountCurrency,
        decimal OutAccountCurrency,
        decimal RunningBalanceInAccountCurrency,
        string? ReferenceNumber,
        int? PeriodId,
        string? Notes
    );

    public sealed record AccountStatementReportDto(
        int AccountId,
        string AccountName,
        int AccountTypeId,
        string AccountCurrencyCode,
        DateTime FromDate,
        DateTime ToDate,
        decimal OpeningBalanceBeforePeriodYER,
        decimal TotalInYER,
        decimal TotalOutYER,
        decimal NetChangeYER,
        decimal ClosingBalanceYER,
        decimal OpeningBalanceInAccountCurrency,
        decimal TotalInAccountCurrency,
        decimal TotalOutAccountCurrency,
        decimal NetChangeAccountCurrency,
        decimal ClosingBalanceInAccountCurrency,
        IReadOnlyList<AccountStatementLineDto> Lines
    );
}
