
namespace Application.DTOs.Periods;
public record PeriodAccountCurrencyBreakdownDto(
    int AccountId,
    string AccountName,
    int MethodId,
    string MethodName,
    int CurrencyId,
    string CurrencyCode,
    decimal TotalInOriginal,
    decimal TotalOutOriginal,
    decimal TotalInYER,
    decimal TotalOutYER,
    decimal NetAmountYER
);

public record PeriodSummaryDto(
    // 1. بيانات الوردية والموقع
    int PeriodId,
    string PeriodName,
    int RegisterId,
    string RegisterName,
    int LocationId,
    string LocationName,
    int OpenedByUserId,
    string OpenedByUsername,
    int? ClosedByUserId,
    string? ClosedByUsername,
    DateTime StartDate,
    DateTime? ClosedAt,
    bool IsClosed,
    bool IsActive,
    string? ClosingNotes,

    // 2. ملخص المبيعات والمرتجعات
    int TotalOrdersCount,
    decimal TotalSalesAmountYER,
    decimal TotalDiscountsYER,
    decimal TotalTaxesYER,
    int TotalReturnsCount,
    decimal TotalReturnsAmountYER,
    decimal NetSalesAfterReturnsYER,

    // 3. جرد درج الصندوق الرئيسي (AccountID = 1) باليمني
    decimal OpeningCashYER,
    decimal DrawerCashInYER,
    decimal DrawerCashOutYER,
    decimal ExpectedCashYER,      // محسوب لحظياً إن كانت مفتوحة، أو المثبت عند الإغلاق
    decimal? ActualCashYER,
    decimal DifferenceYER,
    decimal ClosingAdjustmentYER, // تسوية العجز/الزيادة المسجلة في الصندوق عند الإغلاق

    // 5. التفصيل حسب الحساب وطريقة الدفع والعملة (يظهر فيه السعودي واليمني والكريمي والعمقي!)
    IReadOnlyList<PeriodAccountCurrencyBreakdownDto> CashBreakdown
);