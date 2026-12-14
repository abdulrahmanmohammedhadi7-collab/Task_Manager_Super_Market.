

namespace Application.DTOs.Reports.StatementsReport
{

   // كشف حساب عميل تفصيلي (باليمني YER)
    public sealed record CustomerStatementLineDto(
        DateTime EntryDate,
        string EntryType,          // OPENING_BALANCE, SALE_ORDER, ORDER_RETURN, RECEIPT, SALE, CHANGE, REFUND
        int DocumentId,
        string ReferenceNumber,
        string Description,
        decimal DebitYER,          // يزيد مديونية العميل (+)
        decimal CreditYER,         // ينقص مديونية العميل (-)
        decimal RunningBalanceYER
    );

    public sealed record CustomerStatementReportDto(
        int CustomerId,
        string CustomerName,
        string? Phone,
        decimal CreditLimit,
        DateTime FromDate,
        DateTime ToDate,
        decimal OpeningBalanceBeforePeriodYER,
        decimal TotalDebitYER,
        decimal TotalCreditYER,
        decimal ClosingBalanceYER,
        IReadOnlyList<CustomerStatementLineDto> Lines
    );
}
