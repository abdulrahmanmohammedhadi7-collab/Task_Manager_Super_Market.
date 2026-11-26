

namespace Application.DTOs.Periods_Registers_Locations
{
    public record RegisterDetailsDto(
        int RegisterId,
        string RegisterName,
        int LocationId,
        string LocationName,
        bool IsLocationActive,
        bool IsActive,
        bool HasHistoricalPeriods,
        RegisterOpenPeriodInfoDto? CurrentOpenPeriod,
        DateTime? CreatedAt,
        int CreatedBy,
        DateTime? LastModified,
        int UserModified,
        int? DeactivatedByUserId,
        DateTime? DeactivatedDate
    );
}
