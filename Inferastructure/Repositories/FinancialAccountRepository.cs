
using Application.Interfaces.Persistence;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Inferastructure.Repositories
{
    public class FinancialAccountRepository : GenericRepository<FinancialAccount>, IFinancialAccountRepository
    {
        public FinancialAccountRepository(AppDbContext dbContext) : base(dbContext)
        {
        }
        public async Task<Dictionary<int, decimal>> GetAccountBalancesAsync(IEnumerable<int> accountIds)
        {

            // يقرأ الصافي الجاهز مباشرة من View_FinancialAccountDetails في SQL Server بسرعة O(1)
            return await _dbContext.ViewFinancialAccountDetails
                .AsNoTracking()
                .Where(v => accountIds.Contains(v.AccountId))
                .ToDictionaryAsync(v => v.AccountId, v => v.NetBalance);
        }




    }
}
