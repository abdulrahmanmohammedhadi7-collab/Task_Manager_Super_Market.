

namespace Application.DTOs.Periods
{
    public record ClosePeriodResultDto(
     int PeriodId,
     string PeriodName,
     DateTime StartDate,
     DateTime ClosedAt,
     decimal OpeningCashYER,
     decimal ExpectedCashYER,
     decimal ActualCashYER,
     decimal DifferenceYER,
     int? AdjustmentTransactionId
 );
}
