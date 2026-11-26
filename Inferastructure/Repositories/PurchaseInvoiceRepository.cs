using Application.DTOs.PurchaseInvoices;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Domain.Constants;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Inferastructure.Repositories
{
    public class PurchaseInvoiceRepository : GenericRepository<PurchaseInvoice>, IPurchaseInvoiceRepository
    {
        public PurchaseInvoiceRepository(AppDbContext dbContext) : base(dbContext)
        {
        }

        public async Task<PagedResult<PurchaseInvoiceListItemDto>> GetPurchaseInvoicesPagedAsync(
            string? searchTerm,
            int? supplierId,
            int? locationId,
            int? currencyId,
            int? paymentStatusId,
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

            var query = _dbContext.PurchaseInvoices.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var term = searchTerm.Trim();
                query = query.Where(pi =>
                    pi.InvoiceNumber.StartsWith(term) ||
                    (pi.SupplierInvoiceNo != null && pi.SupplierInvoiceNo.StartsWith(term)) ||
                    pi.Supplier.Name.Contains(term));
            }

            if (supplierId.HasValue && supplierId.Value > 0)
                query = query.Where(pi => pi.SupplierId == supplierId.Value);

            if (locationId.HasValue && locationId.Value > 0)
                query = query.Where(pi => pi.LocationId == locationId.Value);

            if (currencyId.HasValue && currencyId.Value > 0)
                query = query.Where(pi => pi.CurrencyId == currencyId.Value);

            if (paymentStatusId.HasValue && paymentStatusId.Value > 0)
                query = query.Where(pi => pi.PaymentStatusId == paymentStatusId.Value);

            if (fromDate.HasValue)
                query = query.Where(pi => pi.InvoiceDate >= fromDate.Value.Date);

            if (toDate.HasValue)
                query = query.Where(pi => pi.InvoiceDate < toDate.Value.Date.AddDays(1));

            if (isActive.HasValue)
                query = query.Where(pi => pi.IsActive == isActive.Value);

            int totalCount = await query.CountAsync(cancellationToken);

            if (totalCount == 0)
            {
                return new PagedResult<PurchaseInvoiceListItemDto>
                {
                    Items = Array.Empty<PurchaseInvoiceListItemDto>(),
                    TotalCount = 0,
                    PageNumber = 1,
                    PageSize = pageSize
                };
            }

            int maxPage = (int)Math.Ceiling((double)totalCount / pageSize);
            if (pageNumber > maxPage) pageNumber = maxPage;

            var items = await query
                .OrderByDescending(pi => pi.InvoiceDate)
                .ThenByDescending(pi => pi.InvoiceId)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(pi => new PurchaseInvoiceListItemDto(
                    pi.InvoiceId,
                    pi.InvoiceNumber,
                    pi.SupplierInvoiceNo,
                    pi.InvoiceDate,
                    pi.SupplierId,
                    pi.Supplier.Name,
                    pi.LocationId,
                    pi.Location.LocationName,
                    pi.CurrencyId,
                    pi.Currency.CurrencyCode,
                    pi.ExchangeRate,
                    pi.PaymentStatusId,
                    pi.PaymentStatus.StatusName,
                    pi.TotalAmount,
                    pi.DiscountAmount,
                    pi.TaxAmount,
                    pi.PurchaseInvoiceDetails.Count(d => d.IsActive == pi.IsActive),
                    pi.PurchaseReturns.Any(r => r.IsActive),
                    pi.IsActive
                ))
                .ToListAsync(cancellationToken);

            return new PagedResult<PurchaseInvoiceListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageNumber = pageNumber,
                PageSize = pageSize
            };
        }

        public async Task<PurchaseInvoiceFullDetailsDto?> GetPurchaseInvoiceFullDetailsAsync(
     int? invoiceId,
     string? invoiceNumber,
     CancellationToken cancellationToken = default)
        {
            bool searchById = invoiceId.HasValue && invoiceId.Value > 0;
            string? cleanNo = !string.IsNullOrWhiteSpace(invoiceNumber) ? invoiceNumber.Trim() : null;

            if (!searchById && cleanNo == null)
                return null;

            var headerQuery = _dbContext.PurchaseInvoices.AsNoTracking();
            headerQuery = searchById
                ? headerQuery.Where(pi => pi.InvoiceId == invoiceId!.Value)
                : headerQuery.Where(pi => pi.InvoiceNumber == cleanNo!);

            var header = await headerQuery
                .Select(pi => new
                {
                    pi.InvoiceId,
                    pi.InvoiceNumber,
                    pi.SupplierInvoiceNo,
                    pi.InvoiceDate,
                    pi.InvoiceTypeId,
                    InvoiceTypeName = pi.InvoiceType.TypeName,
                    pi.SupplierId,
                    SupplierName = pi.Supplier.Name,
                    SupplierPhone = pi.Supplier.Phone,
                    pi.LocationId,
                    LocationName = pi.Location.LocationName,
                    pi.PeriodId,
                    pi.CurrencyId,
                    CurrencyCode = pi.Currency.CurrencyCode,
                    pi.ExchangeRate,
                    pi.PaymentStatusId,
                    PaymentStatusName = pi.PaymentStatus.StatusName,
                    CreatedByUsername = pi.CreatedByNavigation.Username,
                    pi.TotalAmount,
                    pi.DiscountAmount,
                    pi.TaxAmount,
                    pi.Notes,
                    pi.IsActive,
                    TotalReturned = pi.PurchaseReturns
                        .Where(r => r.IsActive)
                        .Sum(r => (decimal?)r.TotalCreditAmount) ?? 0m,
                    CashRefundedFromSupplier = _dbContext.CashTransactions
                        .Where(ct => ct.IsActive
                                  && ct.IsIncome
                                  && ct.CashFlowDirection == CashFlowDirections.In
                                  && ct.PurchaseReturnId.HasValue
                                  && _dbContext.PurchaseReturns.Any(r =>
                                         r.PurchaseReturnId == ct.PurchaseReturnId.Value
                                      && r.PurchaseInvoiceId == pi.InvoiceId
                                      && r.IsActive))
                        .Sum(ct => (decimal?)ct.OriginalAmount) ?? 0m
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (header == null)
                return null;

            int targetId = header.InvoiceId;

            var rawItems = await _dbContext.PurchaseInvoiceDetails
                .AsNoTracking()
                .Where(d => d.InvoiceId == targetId && d.IsActive == header.IsActive)
                .OrderBy(d => d.DetailId)
                .Select(d => new
                {
                    d.DetailId,
                    d.UnitId,
                    UnitName = d.Unit.UnitName,
                    Barcode = d.Unit.Barcode,
                    ProductId = d.Unit.ProductId,
                    ProductName = d.Unit.Product.Name,
                    d.PiecesPerUnitSnapshot,
                    d.Quantity,
                    d.BonusQuantity,
                    d.UnitPrice,
                    d.DiscountAmount,
                    d.TaxPercentage,
                    d.ExpiryDate,
                    d.TaxAmountOriginal,
                    d.SubTotalOriginal,
                    d.TaxAmountYer,
                    d.SubTotalBaseYer,
                    d.EffectiveUnitCostYer,
                    PrevReturnedQty = d.PurchaseReturnItems
                        .Where(ri => ri.IsActive && ri.PurchaseReturn.IsActive)
                        .Sum(ri => (decimal?)ri.QuantityReturned) ?? 0m
                })
                .ToListAsync(cancellationToken);

            var itemsDto = rawItems.Select(i =>
            {
                decimal totalReceived = Math.Round(i.Quantity + i.BonusQuantity, 3);
                decimal remQty = Math.Max(0m, Math.Round(totalReceived - i.PrevReturnedQty, 3));

                return new PurchaseInvoiceDetailItemDto(
                    i.DetailId, i.UnitId, i.UnitName, i.Barcode, i.ProductId, i.ProductName,
                    i.PiecesPerUnitSnapshot, i.Quantity, i.BonusQuantity, i.PrevReturnedQty, remQty,
                    i.UnitPrice, i.DiscountAmount, i.TaxPercentage, i.ExpiryDate,
                    i.TaxAmountOriginal, i.SubTotalOriginal, i.TaxAmountYer, i.SubTotalBaseYer, i.EffectiveUnitCostYer
                );
            }).ToList();

            var paymentsDto = await _dbContext.PaymentAllocations
                .AsNoTracking()
                .Where(a => a.PurchaseInvoiceID == targetId
                         && a.IsActive
                         && a.CashTransaction.IsActive
                         && !a.CashTransaction.IsIncome
                         && a.CashTransaction.CashFlowDirection == CashFlowDirections.Out
                         && (a.CashTransaction.TransactionType == TransactionTypes.Purchase || a.CashTransaction.TransactionType == TransactionTypes.Payment)
                         && a.PaymentBatch.IsActive == true)
                .OrderBy(a => a.AllocationDate)
                .ThenBy(a => a.AllocationID)
                .Select(a => new PurchaseInvoicePaymentDto(
                    a.AllocationID,
                    a.TransactionID,
                    a.CashTransaction.PaymentMethod.MethodName,
                    a.CashTransaction.Account.AccountName,
                    a.CashTransaction.Currency.CurrencyCode,
                    a.CashTransaction.OriginalAmount,
                    a.CashTransaction.ExchangeRateUsed,
                    a.AllocatedAmount,
                    a.AllocationDate,
                    a.CashTransaction.ReferenceNumber
                ))
                .ToListAsync(cancellationToken);

            decimal totalReturned = MoneyCalculator.RoundDecimal(header.TotalReturned);
            decimal cashRefunded = MoneyCalculator.RoundDecimal(header.CashRefundedFromSupplier);
            decimal grossPaid = MoneyCalculator.RoundDecimal(paymentsDto.Sum(p => p.AllocatedAmount));
            decimal netInvoice = Math.Max(0m, MoneyCalculator.RoundDecimal(header.TotalAmount - totalReturned));
            decimal netPaid = MoneyCalculator.RoundDecimal(grossPaid - cashRefunded);
            decimal remainingDebt = header.IsActive
                ? Math.Max(0m, MoneyCalculator.RoundDecimal(netInvoice - netPaid))
                : 0m;

            return new PurchaseInvoiceFullDetailsDto(
                header.InvoiceId, header.InvoiceNumber, header.SupplierInvoiceNo, header.InvoiceDate,
                header.InvoiceTypeId, header.InvoiceTypeName,
                header.SupplierId, header.SupplierName, header.SupplierPhone,
                header.LocationId, header.LocationName, header.PeriodId,
                header.CurrencyId, header.CurrencyCode, header.ExchangeRate,
                header.PaymentStatusId, header.PaymentStatusName, header.CreatedByUsername,
                header.TotalAmount, header.DiscountAmount, header.TaxAmount,
                totalReturned, netInvoice, netPaid, remainingDebt,
                header.Notes, header.IsActive, itemsDto, paymentsDto
            );
        }

        public async Task<PagedResult<PurchaseReturnListItemDto>> GetPurchaseReturnsPagedAsync(
        string? searchTerm,
        int? purchaseInvoiceId,
        int? supplierId,
        int? locationId,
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

            var query = _dbContext.PurchaseReturns.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var term = searchTerm.Trim();
                query = query.Where(r =>
                    r.ReturnNumber.StartsWith(term) ||
                    r.PurchaseInvoice.InvoiceNumber.StartsWith(term) ||
                    r.Supplier.Name.Contains(term));
            }

            if (purchaseInvoiceId.HasValue && purchaseInvoiceId.Value > 0)
                query = query.Where(r => r.PurchaseInvoiceId == purchaseInvoiceId.Value);

            if (supplierId.HasValue && supplierId.Value > 0)
                query = query.Where(r => r.SupplierId == supplierId.Value);

            if (locationId.HasValue && locationId.Value > 0)
                query = query.Where(r => r.LocationId == locationId.Value);

            if (fromDate.HasValue)
                query = query.Where(r => r.ReturnDate >= fromDate.Value.Date);

            if (toDate.HasValue)
                query = query.Where(r => r.ReturnDate < toDate.Value.Date.AddDays(1));

            if (isActive.HasValue)
                query = query.Where(r => r.IsActive == isActive.Value);

            int totalCount = await query.CountAsync(cancellationToken);

            if (totalCount == 0)
            {
                return new PagedResult<PurchaseReturnListItemDto>
                {
                    Items = Array.Empty<PurchaseReturnListItemDto>(),
                    TotalCount = 0,
                    PageNumber = 1,
                    PageSize = pageSize
                };
            }

            int maxPage = (int)Math.Ceiling((double)totalCount / pageSize);
            if (pageNumber > maxPage) pageNumber = maxPage;

            var items = await query
                .OrderByDescending(r => r.ReturnDate)
                .ThenByDescending(r => r.PurchaseReturnId)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(r => new PurchaseReturnListItemDto(
                    r.PurchaseReturnId,
                    r.ReturnNumber,
                    r.ReturnDate,
                    r.PurchaseInvoiceId,
                    r.PurchaseInvoice.InvoiceNumber,
                    r.SupplierId,
                    r.Supplier.Name,
                    r.LocationId,
                    r.Location.LocationName,
                    r.Currency.CurrencyCode,
                    r.TotalCreditAmount,
                    r.CreatedByNavigation.Username,
                    r.PurchaseReturnItems.Count(i => i.IsActive == r.IsActive),
                    r.IsActive
                ))
                .ToListAsync(cancellationToken);

            return new PagedResult<PurchaseReturnListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageNumber = pageNumber,
                PageSize = pageSize
            };
        }

        public async Task<PurchaseReturnFullDetailsDto?> GetPurchaseReturnFullDetailsAsync(
            int? purchaseReturnId,
            string? returnNumber,
            CancellationToken cancellationToken = default)
        {
            bool searchById = purchaseReturnId.HasValue && purchaseReturnId.Value > 0;
            string? cleanNo = !string.IsNullOrWhiteSpace(returnNumber) ? returnNumber.Trim() : null;

            if (!searchById && cleanNo == null)
                return null;

            var headerQuery = _dbContext.PurchaseReturns.AsNoTracking();
            headerQuery = searchById
                ? headerQuery.Where(r => r.PurchaseReturnId == purchaseReturnId!.Value)
                : headerQuery.Where(r => r.ReturnNumber == cleanNo!);

            var header = await headerQuery
                .Select(r => new
                {
                    r.PurchaseReturnId,
                    r.ReturnNumber,
                    r.ReturnDate,
                    r.PurchaseInvoiceId,
                    OriginalInvoiceNumber = r.PurchaseInvoice.InvoiceNumber,
                    OriginalInvoiceDate = r.PurchaseInvoice.InvoiceDate,
                    r.SupplierId,
                    SupplierName = r.Supplier.Name,
                    SupplierPhone = r.Supplier.Phone,
                    r.LocationId,
                    LocationName = r.Location.LocationName,
                    r.PeriodId,
                    r.CurrencyId,
                    CurrencyCode = r.Currency.CurrencyCode,
                    r.ExchangeRate,
                    CreatedByUsername = r.CreatedByNavigation.Username,
                    r.TaxAmount,
                    r.TotalCreditAmount,
                    r.Notes,
                    r.IsActive
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (header == null)
                return null;

            var itemsDto = await _dbContext.PurchaseReturnItems
                .AsNoTracking()
                .Where(i => i.PurchaseReturnId == header.PurchaseReturnId && i.IsActive == header.IsActive)
                .OrderBy(i => i.PurchaseReturnItemId)
                .Select(i => new PurchaseReturnItemDetailsDto(
                    i.PurchaseReturnItemId,
                    i.DetailId,
                    i.Detail.UnitId,
                    i.Detail.Unit.UnitName,
                    i.Detail.Unit.Barcode,
                    i.Detail.Unit.ProductId,
                    i.Detail.Unit.Product.Name,
                    i.QuantityReturned,
                    i.PiecesPerUnitSnapshot,
                    i.ReasonTypeId,
                    i.ReasonType.Code,
                    i.ReasonType.Description,
                    i.ReturnPrice,
                    i.SubTotalRefundOriginal,
                    i.SubTotalRefundYer
                ))
                .ToListAsync(cancellationToken);

            var cashRefundsDto = await _dbContext.CashTransactions
               .AsNoTracking()
               .Where(ct => ct.PurchaseReturnId == header.PurchaseReturnId
                         && ct.IsActive == header.IsActive
                         && ct.IsIncome
                         && ct.CashFlowDirection == CashFlowDirections.In)
               .OrderBy(ct => ct.TransactionDate)
               .ThenBy(ct => ct.TransactionId)
               .Select(ct => new PurchaseReturnCashRefundDto(
                   ct.TransactionId,
                   ct.PaymentMethod.MethodName,
                   ct.Account.AccountName,
                   ct.Currency.CurrencyCode,
                   ct.OriginalAmount,
                   ct.AmountYer,
                   ct.TransactionDate,
                   ct.ReferenceNumber
               ))
               .ToListAsync(cancellationToken);

            decimal cashRefundedOrig = MoneyCalculator.RoundDecimal(cashRefundsDto.Sum(c => c.OriginalAmount));
            decimal deductedFromDebtOrig = Math.Max(0m, MoneyCalculator.RoundDecimal(header.TotalCreditAmount - cashRefundedOrig));

            return new PurchaseReturnFullDetailsDto(
                header.PurchaseReturnId, header.ReturnNumber, header.ReturnDate,
                header.PurchaseInvoiceId, header.OriginalInvoiceNumber, header.OriginalInvoiceDate,
                header.SupplierId, header.SupplierName, header.SupplierPhone,
                header.LocationId, header.LocationName, header.PeriodId,
                header.CurrencyId, header.CurrencyCode, header.ExchangeRate,
                header.CreatedByUsername, header.TaxAmount, header.TotalCreditAmount,
                cashRefundedOrig, deductedFromDebtOrig, header.Notes, header.IsActive,
                itemsDto, cashRefundsDto
            );
        }
    }
}
