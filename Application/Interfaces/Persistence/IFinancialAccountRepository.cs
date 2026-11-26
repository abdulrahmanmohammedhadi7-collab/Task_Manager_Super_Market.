

using Domain.Entities;

namespace Application.Interfaces.Persistence
{
    public interface IFinancialAccountRepository : IGenericRepository<FinancialAccount>
    {
        Task<Dictionary<int, decimal>> GetAccountBalancesAsync(IEnumerable<int> accountIds);
    }
}
