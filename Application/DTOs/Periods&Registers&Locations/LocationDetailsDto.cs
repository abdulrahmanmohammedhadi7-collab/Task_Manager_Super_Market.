using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.DTOs.Periods_Registers_Locations
{
    public record LocationDetailsDto(
        int LocationId,
        string LocationName,
        string LocationType,
        bool IsActive,
        int ActiveRegistersCount,
        bool HasNonZeroStock,
        bool HasOpenPeriods,
        DateTime? CreatedAt,
        int CreatedBy,
        DateTime? LastModified,
        int UserModified,
        int? DeactivatedByUserId,
        DateTime? DeactivatedDate
    );
}
