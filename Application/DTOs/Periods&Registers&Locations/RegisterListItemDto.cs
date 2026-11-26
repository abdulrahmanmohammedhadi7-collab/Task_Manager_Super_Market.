

namespace Application.DTOs.Periods_Registers_Locations
{
    public record RegisterListItemDto(
        int RegisterId,
        string RegisterName,
        int LocationId,
        string LocationName,
        bool IsLocationActive,
        bool IsActive,
        RegisterOpenPeriodInfoDto? CurrentOpenPeriod
    );

    public record RegisterOpenPeriodInfoDto(
    int PeriodId,
    string PeriodName,
    int CashierUserId,
    string CashierUsername,
    DateTime StartDate
);
}
