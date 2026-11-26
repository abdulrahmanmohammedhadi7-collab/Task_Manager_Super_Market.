

using Application.DTOs.Periods;
using Application.Interfaces.Models;
using Domain.Entities;

namespace Application.Interfaces.Persistence
{
    public interface IPeriodRepository : IGenericRepository<Period>
    {
        Task<string?> GetLinkedRecordsConflictReasonAsync(int periodId, CancellationToken cancellationToken = default);
        Task<PagedResult<PeriodListItemDto>> GetPeriodsPagedAsync(string? searchTerm,int? registerId,int? locationId,int? openedByUserId,bool? isClosed,bool? hasDifference,DateTime? fromDate,DateTime? toDate,bool? isActive,int pageNumber,int pageSize,CancellationToken cancellationToken = default);
        Task<PeriodSummaryDto?> GetPeriodSummaryByIdAsync(int periodId, CancellationToken cancellationToken = default);
    }
}
