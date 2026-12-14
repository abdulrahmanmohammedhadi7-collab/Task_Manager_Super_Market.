using Domain.Entities;

namespace Application.Interfaces.Persistence
{
    public interface IFinancialAccountRepository : IGenericRepository<FinancialAccount>
    {
        Task<Dictionary<int, decimal>> GetAccountBalancesAsync(IEnumerable<int> accountIds);

        // يحسب الرصيد النقدي الفعلي لدرج كاشير وردية محددة (OpeningCashYer + صافي حركات الحساب #1 لنفس PeriodId)
        Task<decimal> GetPeriodCashDrawerBalanceAsync(int periodId, CancellationToken cancellationToken = default);
    }
}
