

namespace Application.DTOs.Periods
{
    public record PeriodListItemDto(
        int PeriodId,
        string Name,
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
        decimal OpeningCashYER,
        decimal? ExpectedCashYER,
        decimal? ActualCashYER,
        decimal DifferenceYer,
        bool IsClosed,
        bool IsActive
    );
}
