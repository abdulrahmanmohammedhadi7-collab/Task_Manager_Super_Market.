
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Domain.Constants;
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


        public async Task<decimal> GetPeriodCashDrawerBalanceAsync(int periodId, CancellationToken cancellationToken = default)
        {
            decimal openingCash = await _dbContext.Periods
                .AsNoTracking()
                .Where(p => p.PeriodId == periodId && p.IsActive)
                .Select(p => (decimal?)p.OpeningCashYer)
                .FirstOrDefaultAsync(cancellationToken) ?? 0m;

            decimal netMovements = await _dbContext.CashTransactions
                .AsNoTracking()
                .Where(ct => ct.PeriodId == periodId
                          && ct.AccountId == SystemAccountConsts.MainCashAccountId
                          && ct.IsActive)
                .SumAsync(ct => ct.IsIncome ? ct.AmountYer : -ct.AmountYer, cancellationToken);

            return MoneyCalculator.RoundDecimal(openingCash + netMovements);
        }


    }
}
