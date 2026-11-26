
namespace Application.DTOs.Periods
{
    public record CurrentOpenPeriodDto(
    int PeriodId,
    string Name,
    DateTime StartDate,
    decimal OpeningCashYER,
    int RegisterId,
    string RegisterName,
    int LocationId,
    string LocationName,
    int OpenedByUserId,
    string OpenedByUsername
);
}
