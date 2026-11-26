

namespace Application.DTOs.Periods_Registers_Locations
{
    public record LocationListItemDto(
        int LocationId,
        string LocationName,
        string LocationType,
        bool IsActive,
        int ActiveRegistersCount,
        bool HasNonZeroStock
    );

}
