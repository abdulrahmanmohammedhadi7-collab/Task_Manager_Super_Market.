

using Domain.Entities;

namespace Application.Interfaces.Persistence
{
    public interface ILocationRepository : IGenericRepository<Location>
    {
        Task<string?> GetDeactivationConflictReasonAsync(int locationId, CancellationToken cancellationToken = default);
        Task<bool> HasWarehouseHistoryAsync(int locationId, CancellationToken cancellationToken = default);

    }
}
