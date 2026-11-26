using Application.DTOs.PaymentBatches;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Domain.Constants;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Inferastructure.Repositories
{
    public class PaymentBatchRepository : GenericRepository<PaymentBatch>, IPaymentBatchRepository
    {
        public PaymentBatchRepository(AppDbContext dbContext) : base(dbContext)
        {
        }

        public async Task<PagedResult<PaymentBatchListItemDto>> GetPaymentBatchesPagedAsync(
            string? batchType,
            int? customerId,
            int? supplierId,
            int? periodId,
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

            var query = _dbContext.PaymentBatches.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(batchType))
            {
                string type = batchType.Trim().ToUpperInvariant();
                query = query.Where(b => b.BatchType == type);
            }

            if (customerId.HasValue && customerId.Value > 0)
                query = query.Where(b => b.CustomerID == customerId.Value);

            if (supplierId.HasValue && supplierId.Value > 0)
                query = query.Where(b => b.SupplierId == supplierId.Value);

            if (periodId.HasValue && periodId.Value > 0)
                query = query.Where(b => b.PeriodID == periodId.Value);

            if (fromDate.HasValue)
                query = query.Where(b => b.BatchDate >= fromDate.Value.Date);

            if (toDate.HasValue)
                query = query.Where(b => b.BatchDate < toDate.Value.Date.AddDays(1));

            if (isActive.HasValue)
                query = query.Where(b => b.IsActive == isActive.Value);

            int totalCount = await query.CountAsync(cancellationToken);

            if (totalCount == 0)
            {
                return new PagedResult<PaymentBatchListItemDto>
                {
                    Items = Array.Empty<PaymentBatchListItemDto>(),
                    TotalCount = 0,
                    PageNumber = 1,
                    PageSize = pageSize
                };
            }

            int maxPage = (int)Math.Ceiling((double)totalCount / pageSize);
            if (pageNumber > maxPage) pageNumber = maxPage;

            var items = await query
                .OrderByDescending(b => b.BatchDate)
                .ThenByDescending(b => b.PaymentBatchID)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(b => new PaymentBatchListItemDto(
                    b.PaymentBatchID,
                    b.BatchType,
                    b.BatchDate,
                    b.PeriodID,
                    b.CustomerID,
                    b.Customer != null ? b.Customer.Name : null,
                    b.SupplierId,
                    b.Supplier != null ? b.Supplier.Name : null,
                    _dbContext.CashTransactions
                        .Where(ct => ct.PaymentBatchId == b.PaymentBatchID
                                  && ct.IsActive == b.IsActive
                                  && ct.TransactionType != TransactionTypes.Change)
                        .Sum(ct => (decimal?)ct.AmountYer) ?? 0m,
                    b.CreatedByUser.Username,
                    b.Notes,
                    b.IsActive
                ))
                .ToListAsync(cancellationToken);

            return new PagedResult<PaymentBatchListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageNumber = pageNumber,
                PageSize = pageSize
            };
        }

        public async Task<PaymentBatchFullDetailsDto?> GetPaymentBatchDetailsByIdAsync(
            int paymentBatchId,
            CancellationToken cancellationToken = default)
        {
            var header = await _dbContext.PaymentBatches
                .AsNoTracking()
                .Where(b => b.PaymentBatchID == paymentBatchId)
                .Select(b => new
                {
                    b.PaymentBatchID,
                    b.BatchType,
                    b.BatchDate,
                    b.PeriodID,
                    b.CustomerID,
                    CustomerName = b.Customer != null ? b.Customer.Name : null,
                    b.SupplierId,
                    SupplierName = b.Supplier != null ? b.Supplier.Name : null,
                    CreatedByUsername = b.CreatedByUser.Username,
                    b.Notes,
                    b.IsActive
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (header == null) return null;

            var transactions = await _dbContext.CashTransactions
                .AsNoTracking()
                .Where(ct => ct.PaymentBatchId == paymentBatchId && ct.IsActive == header.IsActive)
                .OrderBy(ct => ct.TransactionId)
                .Select(ct => new PaymentBatchTransactionItemDto(
                    ct.TransactionId,
                    ct.PaymentMethod.MethodName,
                    ct.Account.AccountName,
                    ct.Currency.CurrencyCode,
                    ct.OriginalAmount,
                    ct.ExchangeRateUsed,
                    ct.AmountYer,
                    ct.CashFlowDirection,
                    ct.TransactionType,
                    ct.ReferenceNumber
                ))
                .ToListAsync(cancellationToken);

            var allocations = await _dbContext.PaymentAllocations
                .AsNoTracking()
                .Where(a => a.PaymentBatchID == paymentBatchId && a.IsActive == header.IsActive)
                .OrderBy(a => a.AllocationID)
                .Select(a => new PaymentBatchAllocationItemDto(
                    a.AllocationID,
                    a.TransactionID,
                    a.OrderID.HasValue ? "ORDER" : (a.PurchaseInvoiceID.HasValue ? "PURCHASE_INVOICE" : "OPENING_BALANCE"),
                    a.OrderID ?? a.PurchaseInvoiceID ?? a.OpeningBalanceID ?? 0,
                    a.Order != null
                        ? a.Order.ReceiptNumber
                        : (a.PurchaseInvoice != null ? a.PurchaseInvoice.InvoiceNumber : "رصيد افتتاحي"),
                    a.AllocatedAmount,
                    a.AllocationDate
                ))
                .ToListAsync(cancellationToken);

            decimal totalYER = MoneyCalculator.RoundDecimal(
                transactions.Where(t => t.TransactionType != TransactionTypes.Change).Sum(t => t.AmountYER));

            return new PaymentBatchFullDetailsDto(
                header.PaymentBatchID, header.BatchType, header.BatchDate, header.PeriodID,
                header.CustomerID, header.CustomerName, header.SupplierId, header.SupplierName,
                header.CreatedByUsername, header.Notes, header.IsActive, totalYER,
                transactions, allocations
            );
        }
    }
}
