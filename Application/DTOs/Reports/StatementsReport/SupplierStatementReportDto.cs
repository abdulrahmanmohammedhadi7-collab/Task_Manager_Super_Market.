

namespace Application.DTOs.Reports.StatementsReport
{

   //. كشف حساب مورد تفصيلي متعدد العملات (YER / SAR / USD)
    public sealed record SupplierStatementLineDto(
        DateTime EntryDate,
        string EntryType,          // OPENING_BALANCE, PURCHASE_INVOICE, PURCHASE_RETURN, PURCHASE, PAYMENT, RECEIPT
        int DocumentId,
        string ReferenceNumber,
        string Description,
        decimal CreditAmount,      // يزيد ما علينا للمورد (+) بعملة المورد
        decimal DebitAmount,       // ينقص ما علينا للمورد (-) بعملة المورد
        decimal RunningBalance
    );

    public sealed record SupplierStatementReportDto(
        int SupplierId,
        string SupplierName,
        string? Phone,
        int CurrencyId,
        string CurrencyCode,
        DateTime FromDate,
        DateTime ToDate,
        decimal OpeningBalanceBeforePeriod,
        decimal TotalCreditAmount,
        decimal TotalDebitAmount,
        decimal ClosingBalance,
        IReadOnlyList<SupplierStatementLineDto> Lines
    );

}
