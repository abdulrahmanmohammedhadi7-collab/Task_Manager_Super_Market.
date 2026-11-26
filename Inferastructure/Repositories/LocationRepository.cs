using Application.Interfaces.Persistence;
using Domain.Constants;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;


namespace Inferastructure.Repositories
{
    public class LocationRepository : GenericRepository<Location>, ILocationRepository
    {
        public LocationRepository(AppDbContext dbContext) : base(dbContext)
        {
        }

        public async Task<bool> HasWarehouseHistoryAsync(int locationId, CancellationToken cancellationToken = default)
        {
            return await _dbContext.Locations
                .AsNoTracking()
                .Where(l => l.LocationId == locationId)
                .Select(l =>
                    _dbContext.InventoryBalances.Any(ib => ib.LocationId == l.LocationId) ||
                    _dbContext.InventoryLogs.Any(il => il.LocationId == l.LocationId) ||
                    _dbContext.TransferOrders.Any(t => t.FromLocationId == l.LocationId || t.ToLocationId == l.LocationId))
                .FirstOrDefaultAsync(cancellationToken);
        }
        public async Task<string?> GetDeactivationConflictReasonAsync(int locationId, CancellationToken cancellationToken = default)
        {
            var status = await _dbContext.Locations
                .AsNoTracking()
                .Where(l => l.LocationId == locationId)
                .Select(l => new
                {
                    l.LocationType,
                    HasOpenPeriods = _dbContext.Periods.Any(
                        p => p.Register.LocationId == l.LocationId && !p.IsClosed && p.IsActive),
                    HasActiveRegisters = _dbContext.Registers.Any(
                        r => r.LocationId == l.LocationId && r.IsActive),
                    HasNonZeroStock = _dbContext.InventoryBalances.Any(
                        ib => ib.LocationId == l.LocationId && ib.Quantity != 0m),
                    HasAnotherActiveBranch = _dbContext.Locations.Any(
                        other => other.LocationId != l.LocationId && other.IsActive && other.LocationType == LocationTypes.Branch)
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (status == null) return null;

            if (status.HasOpenPeriods)
                return "وجود وردية مفتوحة حالياً داخل هذا الموقع. يجب إغلاق الوردية أولاً.";

            if (status.HasActiveRegisters)
                return "وجود أجهزة كاشير فعالة مرتبطة بهذا الموقع. يجب تعطيلها أولاً.";

            if (status.HasNonZeroStock)
                return "وجود كميات مخزون متبقية (غير صفرية) في هذا الموقع. يجب تحويل البضاعة أو تصفيتها أولاً حتى لا تختفي من تقييم المخزون.";

            if (status.LocationType == LocationTypes.Branch && !status.HasAnotherActiveBranch)
                return "هذا هو فرع البيع الفعال الوحيد في النظام ولا يمكن تعطيله.";

            return null;
        }
    }
}
