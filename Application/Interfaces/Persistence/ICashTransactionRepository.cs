using Application.DTOs.CashTransactions;
using Domain.Entities;

namespace Application.Interfaces.Persistence
{
    public interface ICashTransactionRepository : IGenericRepository<CashTransaction>
    {
        Task<CashTransactionsReportDto> GetCashTransactionsPagedAsync(
            int? accountId,
            int? methodId,
            int? currencyId,
            int? periodId,
            int? expenseCategoryId,
            string? transactionType,
            bool? isIncome,
            DateTime? fromDate,
            DateTime? toDate,
            bool? isActive,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default);
    }
}
