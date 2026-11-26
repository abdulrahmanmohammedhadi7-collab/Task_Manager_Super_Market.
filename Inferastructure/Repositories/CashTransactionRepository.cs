

using Application.DTOs.CashTransactions;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Inferastructure.Repositories
{
    public class CashTransactionRepository : GenericRepository<CashTransaction>, ICashTransactionRepository
    {
        public CashTransactionRepository(AppDbContext dbContext) : base(dbContext)
        {
        }

        public async Task<CashTransactionsReportDto> GetCashTransactionsPagedAsync(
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
            CancellationToken cancellationToken = default)
        {
            if (pageNumber < 1) pageNumber = 1;
            if (pageSize < 1) pageSize = 10;
            if (pageSize > 100) pageSize = 100;

            var query = _dbContext.CashTransactions.AsNoTracking().AsQueryable();

            if (accountId.HasValue && accountId.Value > 0)
                query = query.Where(ct => ct.AccountId == accountId.Value);

            if (methodId.HasValue && methodId.Value > 0)
                query = query.Where(ct => ct.MethodId == methodId.Value);

            if (currencyId.HasValue && currencyId.Value > 0)
                query = query.Where(ct => ct.CurrencyId == currencyId.Value);

            if (periodId.HasValue && periodId.Value > 0)
                query = query.Where(ct => ct.PeriodId == periodId.Value);

            if (expenseCategoryId.HasValue && expenseCategoryId.Value > 0)
                query = query.Where(ct => ct.ExpenseCategoryId == expenseCategoryId.Value);

            if (!string.IsNullOrWhiteSpace(transactionType))
            {
                string type = transactionType.Trim().ToUpperInvariant();
                query = query.Where(ct => ct.TransactionType == type);
            }

            if (isIncome.HasValue)
                query = query.Where(ct => ct.IsIncome == isIncome.Value);

            if (fromDate.HasValue)
                query = query.Where(ct => ct.TransactionDate >= fromDate.Value.Date);

            if (toDate.HasValue)
                query = query.Where(ct => ct.TransactionDate < toDate.Value.Date.AddDays(1));

            if (isActive.HasValue)
                query = query.Where(ct => ct.IsActive == isActive.Value);

            // تجميع العدد الكلي + إجمالي الداخل والخارج للفترة في استعلام واحد!
            var summary = await query
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    TotalCount = g.Count(),
                    TotalInYER = g.Sum(ct => ct.IsIncome ? ct.AmountYer : 0m),
                    TotalOutYER = g.Sum(ct => !ct.IsIncome ? ct.AmountYer : 0m)
                })
                .FirstOrDefaultAsync(cancellationToken);

            int totalCount = summary?.TotalCount ?? 0;

            if (totalCount == 0)
            {
                return new CashTransactionsReportDto(
                    0m, 0m, 0m,
                    new PagedResult<CashTransactionListItemDto>
                    {
                        Items = Array.Empty<CashTransactionListItemDto>(),
                        TotalCount = 0,
                        PageNumber = 1,
                        PageSize = pageSize
                    });
            }

            int maxPage = (int)Math.Ceiling((double)totalCount / pageSize);
            if (pageNumber > maxPage) pageNumber = maxPage;

            var items = await query
                .OrderByDescending(ct => ct.TransactionDate)
                .ThenByDescending(ct => ct.TransactionId)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(ct => new CashTransactionListItemDto(
                    ct.TransactionId,
                    ct.TransactionDate,
                    ct.AccountId,
                    ct.Account.AccountName,
                    ct.MethodId,
                    ct.PaymentMethod.MethodName,
                    ct.CurrencyId,
                    ct.Currency.CurrencyCode,
                    ct.OriginalAmount,
                    ct.ExchangeRateUsed,
                    ct.AmountYer,
                    ct.TransactionType,
                    ct.CashFlowDirection,
                    ct.IsIncome,
                    ct.PeriodId,
                    ct.ExpenseCategoryId,
                    ct.ExpenseCategory != null ? ct.ExpenseCategory.Name : null,
                    ct.ReferenceNumber,
                    ct.TransferGroupId,
                    ct.Notes,
                    ct.CreatedByUser.Username,
                    ct.IsActive
                ))
                .ToListAsync(cancellationToken);

            decimal totalIn = MoneyCalculator.RoundDecimal(summary!.TotalInYER);
            decimal totalOut = MoneyCalculator.RoundDecimal(summary.TotalOutYER);

            return new CashTransactionsReportDto(
                TotalInYER: totalIn,
                TotalOutYER: totalOut,
                NetFlowYER: MoneyCalculator.RoundDecimal(totalIn - totalOut),
                PagedTransactions: new PagedResult<CashTransactionListItemDto>
                {
                    Items = items,
                    TotalCount = totalCount,
                    PageNumber = pageNumber,
                    PageSize = pageSize
                }
            );
        }
    }
}
