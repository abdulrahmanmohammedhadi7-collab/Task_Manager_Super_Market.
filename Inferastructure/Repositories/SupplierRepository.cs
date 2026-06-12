using Application.Interfaces;
using Domain.Entities;
using Domain.Entities_Views;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Inferastructure.Repositories
{
    public class SupplierRepository : GenericRepository<Supplier>, ISupplierRepository
    {
        public SupplierRepository(AppDbContext dbContext) : base(dbContext) { }

        public async Task<bool> IsNameUniqueAsync(string name, int? excludeId = null) =>
      !await _dbContext.Suppliers.AsNoTracking().AnyAsync(s => s.Name == name && s.SupplierId != excludeId);

        public async Task<bool> IsPhoneUniqueAsync(string phone, int? excludeId = null) =>
            !await _dbContext.Suppliers.AsNoTracking().AnyAsync(s => s.Phone == phone && s.SupplierId != excludeId);

        public async Task<(IReadOnlyList<Supplier> Items, int TotalCount)>  SearchSuppliersPagedAsync(string? searchTerm, int pageNumber, int pageSize)
        {
            var query = _dbSet
                .AsNoTracking()
                .Where(s => s.IsActive);

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                searchTerm = searchTerm.Trim();

                query = query.Where(s =>
                    s.Name.Contains(searchTerm) ||
                    (s.Phone != null && s.Phone.Contains(searchTerm)));
            }

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderByDescending(s => s.SupplierId)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task<IReadOnlyList<ViewSupplierBalance>> GetAllSupplierBalancesAsync() =>
            await _dbContext.ViewSupplierBalances.AsNoTracking().OrderByDescending(s => s.TotalBalanceYer).ToListAsync();
    }
}
