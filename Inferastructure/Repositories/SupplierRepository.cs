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

        public async Task<IReadOnlyList<ViewSupplierBalance>> GetAllSupplierBalancesAsync() =>
            await _dbContext.ViewSupplierBalances.AsNoTracking().OrderByDescending(s => s.TotalBalanceYer).ToListAsync();
    }
}
