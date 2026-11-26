using Application.Interfaces.Persistence;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Inferastructure.Repositories
{

    public class OpeningBalanceRepository : GenericRepository<OpeningBalance>, IOpeningBalanceRepository
    {
        public OpeningBalanceRepository(AppDbContext dbContext) : base(dbContext) { }

        public async Task<bool> HasFinancialTransactionsAsync(int? supplierId, int? customerId)
        {
            // 1. إذا كان مورداً
            if (supplierId.HasValue)
            {
                // 🌟 استعلام אחד يفحص الجدولين معاً (يُترجم لـ EXISTS مع OR)
                return await _dbContext.PurchaseInvoices.AsNoTracking()
                            .AnyAsync(pi => pi.SupplierId == supplierId.Value && pi.IsActive == true)
                       || await _dbContext.CashTransactions.AsNoTracking()
                            .AnyAsync(ct => ct.SupplierId == supplierId.Value && ct.IsActive == true);
            }

            // 2. إذا كان عميلاً
            if (customerId.HasValue)
            {
                return await _dbContext.Orders.AsNoTracking()
                            .AnyAsync(o => o.CustomerId == customerId.Value && o.IsActive == true)
                       || await _dbContext.CashTransactions.AsNoTracking()
                            .AnyAsync(ct => ct.CustomerId == customerId.Value && ct.IsActive == true);
            }

            return false;
        }
    }
}
