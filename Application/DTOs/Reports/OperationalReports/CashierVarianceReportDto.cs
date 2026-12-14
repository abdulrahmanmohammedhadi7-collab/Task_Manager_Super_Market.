namespace Application.DTOs.Reports.OperationalReports;

public sealed record CashierVarianceSummaryItemDto(
    int CashierUserId,
    string CashierUsername,
    string CashierFullName,
    int ClosedPeriodsCount,
    int ShortagePeriodsCount,
    int OveragePeriodsCount,
    int ExactMatchPeriodsCount,
    decimal TotalShortageYER,      // قيمة موجبة تمثل إجمالي العجز
    decimal TotalOverageYER,       // قيمة موجبة تمثل إجمالي الزيادة
    decimal NetVarianceYER         // الصافي (سالب = عجز صافي، موجب = زيادة صافية)
);

public sealed record ClosedPeriodVarianceDetailDto(
    int PeriodId,
    string PeriodName,
    int LocationId,
    string LocationName,
    string RegisterName,
    int CashierUserId,
    string CashierUsername,
    string? ClosedByUsername,
    DateTime StartDate,
    DateTime ClosedAt,
    decimal OpeningCashYER,
    decimal ExpectedCashYER,
    decimal ActualCashYER,
    decimal DifferenceYER,
    string? ClosingNotes
);

public sealed record CashierVarianceReportDto(
    DateTime FromDate,
    DateTime ToDate,
    int? LocationId,
    int? CashierUserId,
    int TotalClosedPeriodsCount,
    int ShortagePeriodsCount,
    int OveragePeriodsCount,
    int ExactMatchPeriodsCount,
    decimal TotalShortageYER,
    decimal TotalOverageYER,
    decimal NetVarianceYER,
    IReadOnlyList<CashierVarianceSummaryItemDto> CashierSummaries,
    IReadOnlyList<ClosedPeriodVarianceDetailDto> Periods
);