namespace Application.DTOs.Reports.SalesReports;

public sealed record SalesSummaryBucketDto(
    string PeriodKey,                // "2026-04-12" لليومي أو "2026-04" للشهري
    DateTime PeriodStartDate,
    int OrdersCount,
    int ReturnsCount,
    decimal GrossSalesBeforeTaxYER,
    decimal TotalDiscountsYER,
    decimal GrossSalesTaxYER,
    decimal GrossSalesIncludingTaxYER,
    decimal ReturnsBeforeTaxYER,
    decimal ReturnsTaxYER,
    decimal TotalReturnsIncludingTaxYER,
    decimal NetSalesBeforeTaxYER,
    decimal NetTaxYER,
    decimal NetSalesIncludingTaxYER,
    decimal GrossCostOfGoodsSoldYER,
    decimal RestockedReturnsCostYER,
    decimal NetCostOfGoodsSoldYER,
    decimal DamagedReturnsCostYER,
    decimal GrossProfitYER,
    decimal ProfitMarginPercent,
    decimal AverageOrderValueYER
);

public sealed record SalesPaymentBreakdownDto(
    decimal CashNetCollectedYER,     // صافي الكاش (قبض المبيعات - الباقي - الردود النقدية للمرتجعات)
    decimal BankTransferCollectedYER,
    decimal CardCollectedYER,
    decimal NetCreditSalesYER        // صافي الآجل خلال الفترة (صافي المبيعات شامل الضريبة - صافي التحصيل الفوري)
);

public sealed record SalesSummaryReportDto(
    DateTime FromDate,
    DateTime ToDate,
    string GroupBy,
    int? LocationId,
    int? CashierUserId,
    int TotalOrdersCount,
    int TotalReturnsCount,
    decimal GrossSalesBeforeTaxYER,
    decimal TotalDiscountsYER,
    decimal GrossSalesTaxYER,
    decimal GrossSalesIncludingTaxYER,
    decimal ReturnsBeforeTaxYER,
    decimal ReturnsTaxYER,
    decimal TotalReturnsIncludingTaxYER,
    decimal NetSalesBeforeTaxYER,
    decimal NetTaxYER,
    decimal NetSalesIncludingTaxYER,
    decimal GrossCostOfGoodsSoldYER,
    decimal RestockedReturnsCostYER,
    decimal NetCostOfGoodsSoldYER,
    decimal DamagedReturnsCostYER,
    decimal GrossProfitYER,
    decimal ProfitMarginPercent,
    decimal AverageOrderValueYER,
    SalesPaymentBreakdownDto PaymentBreakdown,
    IReadOnlyList<SalesSummaryBucketDto> Buckets
);