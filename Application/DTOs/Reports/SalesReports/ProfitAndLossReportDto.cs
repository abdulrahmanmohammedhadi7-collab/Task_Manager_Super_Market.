namespace Application.DTOs.Reports.SalesReports;

public sealed record ExpenseBreakdownItemDto(
    int ExpenseCategoryId,
    string ExpenseCategoryName,
    int TransactionsCount,
    decimal TotalAmountYER,
    decimal ShareOfExpensesPercent
);

public sealed record ProfitAndLossReportDto(
    DateTime FromDate,
    DateTime ToDate,
    int? LocationId,

    // 1. الإيرادات (قبل الضريبة - لأن الضريبة التزام للدولة وليست إيراداً)
    decimal GrossSalesBeforeTaxYER,
    decimal SalesReturnsBeforeTaxYER,
    decimal NetRevenueYER,
    decimal NetTaxLiabilityYER,

    // 2. تكلفة البضاعة المباعة التشغيلية (تطرح منها كامل تكلفة المرتجعات، ثم يُفصل التالف أدناه بشفافية بدون ازدواجية)
    decimal SalesCostYER,
    decimal ReturnedItemsTotalCostYER,
    decimal OperatingCostOfGoodsSoldYER,

    // 3. مجمل الربح التشغيلي
    decimal GrossProfitYER,
    decimal GrossMarginPercent,

    // 4. المصروفات التشغيلية
    decimal TotalOperatingExpensesYER,
    IReadOnlyList<ExpenseBreakdownItemDto> ExpenseBreakdown,

    // 5. خسائر التالف والتسويات الجردية وفروقات الورديات
    decimal DamagedReturnsLossYER,
    decimal InventoryNegativeAdjustmentsLossYER,
    decimal InventoryPositiveAdjustmentsGainYER,
    decimal PeriodCashVarianceNetYER,

    // 6. صافي الربح النهائي
    decimal NetProfitYER,
    decimal NetProfitMarginPercent
);