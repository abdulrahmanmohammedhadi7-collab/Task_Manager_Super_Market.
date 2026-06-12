using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;

namespace Inferastructure.Repositories
{
    public class InventoryBalanceRepository : GenericRepository<InventoryBalance>, IInventoryBalanceRepository
    {
        public InventoryBalanceRepository(AppDbContext dbContext) : base(dbContext)
        {
        }

        public async Task<bool> HasPositiveBalanceAsync(int productId)
        {
            return await _dbContext.InventoryBalances
                .AsNoTracking()
                .AnyAsync(ib => ib.ProductId == productId && ib.Quantity > 0);
        }

     
    }
}