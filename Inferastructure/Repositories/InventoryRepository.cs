using Application.DTOs.Inventory;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Inferastructure.Repositories
{
    public class InventoryRepository : IInventoryRepository
    {
        private readonly AppDbContext _dbContext;
        public InventoryRepository(AppDbContext dbContext) => _dbContext = dbContext;

        public async Task<PagedResult<InventoryBalanceItemDto>> GetInventoryBalancesPagedAsync(
            string? searchTerm,
            int? locationId,
            int? categoryId,
            bool onlyLowStock,
            bool? onlyInStock,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            if (pageNumber < 1) pageNumber = 1;
            if (pageSize < 1) pageSize = 10;
            if (pageSize > 100) pageSize = 100;

            var query = _dbContext.InventoryBalances
                .AsNoTracking()
                .Where(ib => ib.Location.IsActive && ib.Product.IsActive);

            if (locationId.HasValue && locationId.Value > 0)
                query = query.Where(ib => ib.LocationId == locationId.Value);

            if (categoryId.HasValue && categoryId.Value > 0)
                query = query.Where(ib => ib.Product.CategoryId == categoryId.Value);

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var term = searchTerm.Trim();
                query = query.Where(ib =>
                    ib.Product.Name.Contains(term) ||
                    ib.Product.ProductUnits.Any(u => u.IsActive && u.Barcode.StartsWith(term)));
            }

            if (onlyLowStock)
                query = query.Where(ib => ib.Quantity <= ib.Product.MinStockLevel);

            if (onlyInStock == true)
                query = query.Where(ib => ib.Quantity > 0m);
            else if (onlyInStock == false)
                query = query.Where(ib => ib.Quantity == 0m);

            int totalCount = await query.CountAsync(cancellationToken);

            if (totalCount == 0)
            {
                return new PagedResult<InventoryBalanceItemDto>
                {
                    Items = Array.Empty<InventoryBalanceItemDto>(),
                    TotalCount = 0,
                    PageNumber = 1,
                    PageSize = pageSize
                };
            }

            int maxPage = (int)Math.Ceiling((double)totalCount / pageSize);
            if (pageNumber > maxPage) pageNumber = maxPage;

            var items = await query
                .OrderBy(ib => ib.Quantity <= ib.Product.MinStockLevel ? 0 : 1)
                .ThenBy(ib => ib.Product.Name)
                .ThenBy(ib => ib.Location.LocationName)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(ib => new
                {
                    ib.LocationId,
                    ib.Location.LocationName,
                    ib.Location.LocationType,
                    ib.ProductId,
                    ProductName = ib.Product.Name,
                    ib.Product.CategoryId,
                    CategoryName = ib.Product.Category!.Name,
                    BaseUnit = ib.Product.ProductUnits
                        .Where(u => u.PiecesPerUnit == 1m && u.IsActive)
                        .Select(u => new { u.UnitName, u.Barcode })
                        .FirstOrDefault(),
                    ib.Quantity,
                    ib.Product.MinStockLevel,
                    ib.LastModified
                })
                .Select(x => new InventoryBalanceItemDto(
                    x.LocationId,
                    x.LocationName,
                    x.LocationType,
                    x.ProductId,
                    x.ProductName,
                    x.CategoryId,
                    x.CategoryName,
                    x.BaseUnit != null ? x.BaseUnit.UnitName : null,
                    x.BaseUnit != null ? x.BaseUnit.Barcode : null,
                    x.Quantity,
                    x.MinStockLevel,
                    x.Quantity <= x.MinStockLevel,
                    x.LastModified
                ))
                .ToListAsync(cancellationToken);

            return new PagedResult<InventoryBalanceItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageNumber = pageNumber,
                PageSize = pageSize
            };
        }

        public async Task<InventoryValuationReportDto> GetInventoryValuationPagedAsync(
            string? searchTerm,
            int? categoryId,
            bool onlyLowStock,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            if (pageNumber < 1) pageNumber = 1;
            if (pageSize < 1) pageSize = 10;
            if (pageSize > 100) pageSize = 100;

            var query = _dbContext.ViewInventoryValuations.AsNoTracking().AsQueryable();

            if (categoryId.HasValue && categoryId.Value > 0)
                query = query.Where(v => v.CategoryId == categoryId.Value);

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var term = searchTerm.Trim();
                query = query.Where(v => v.ProductName.Contains(term) || v.Barcode.StartsWith(term));
            }

            if (onlyLowStock)
                query = query.Where(v => v.TotalBaseQuantity <= v.MinStockLevel);

            var totals = await query
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    TotalCount = g.Count(),
                    LowStockCount = g.Count(v => v.TotalBaseQuantity <= v.MinStockLevel),
                    GrandCost = g.Sum(v => v.TotalCostValueYER),
                    GrandSale = g.Sum(v => v.TotalValue)
                })
                .FirstOrDefaultAsync(cancellationToken);

            int totalCount = totals?.TotalCount ?? 0;

            if (totalCount == 0)
            {
                return new InventoryValuationReportDto(
                    0m, 0m, 0m, 0, 0,
                    new PagedResult<InventoryValuationItemDto>
                    {
                        Items = Array.Empty<InventoryValuationItemDto>(),
                        TotalCount = 0,
                        PageNumber = 1,
                        PageSize = pageSize
                    });
            }

            int maxPage = (int)Math.Ceiling((double)totalCount / pageSize);
            if (pageNumber > maxPage) pageNumber = maxPage;

            var items = await query
                .OrderByDescending(v => v.TotalCostValueYER)
                .ThenBy(v => v.ProductName)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(v => new InventoryValuationItemDto(
                    v.ProductId,
                    v.ProductName,
                    v.CategoryId,
                    v.CategoryName,
                    v.MinStockLevel,
                    v.TotalBaseQuantity,
                    v.BaseUnitId,
                    v.UnitName,
                    v.Barcode,
                    v.BaseSalePrice,
                    v.CurrencyId,
                    v.ExchangeRateUsed,
                    v.BaseUnitCostYER,
                    v.TotalCostValueYER,
                    v.TotalValue
                ))
                .ToListAsync(cancellationToken);

            decimal grandCost = MoneyCalculator.RoundDecimal(totals!.GrandCost);
            decimal grandSale = MoneyCalculator.RoundDecimal(totals.GrandSale);

            return new InventoryValuationReportDto(
                GrandTotalCostValueYER: grandCost,
                GrandTotalSaleValueYER: grandSale,
                EstimatedTotalProfitYER: MoneyCalculator.RoundDecimal(grandSale - grandCost),
                TotalProductsCount: totalCount,
                LowStockProductsCount: totals.LowStockCount,
                PagedItems: new PagedResult<InventoryValuationItemDto>
                {
                    Items = items,
                    TotalCount = totalCount,
                    PageNumber = pageNumber,
                    PageSize = pageSize
                }
            );
        }

        public async Task<PagedResult<InventoryLogItemDto>> GetInventoryLogsPagedAsync(
            int? productId,
            int? unitId,
            int? locationId,
            int? reasonTypeId,
            DateTime? fromDate,
            DateTime? toDate,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            if (pageNumber < 1) pageNumber = 1;
            if (pageSize < 1) pageSize = 10;
            if (pageSize > 100) pageSize = 100;

            var query = _dbContext.InventoryLogs
                .AsNoTracking()
                .Where(l => l.IsActive);

            if (productId.HasValue && productId.Value > 0)
                query = query.Where(l => l.Unit.ProductId == productId.Value);

            if (unitId.HasValue && unitId.Value > 0)
                query = query.Where(l => l.UnitId == unitId.Value);

            if (locationId.HasValue && locationId.Value > 0)
                query = query.Where(l => l.LocationId == locationId.Value);

            if (reasonTypeId.HasValue && reasonTypeId.Value > 0)
                query = query.Where(l => l.ReasonTypeId == reasonTypeId.Value);

            if (fromDate.HasValue)
                query = query.Where(l => l.LogDate >= fromDate.Value.Date);

            if (toDate.HasValue)
                query = query.Where(l => l.LogDate < toDate.Value.Date.AddDays(1));

            int totalCount = await query.CountAsync(cancellationToken);

            if (totalCount == 0)
            {
                return new PagedResult<InventoryLogItemDto>
                {
                    Items = Array.Empty<InventoryLogItemDto>(),
                    TotalCount = 0,
                    PageNumber = 1,
                    PageSize = pageSize
                };
            }

            int maxPage = (int)Math.Ceiling((double)totalCount / pageSize);
            if (pageNumber > maxPage) pageNumber = maxPage;

            var items = await query
                .OrderByDescending(l => l.LogDate)
                .ThenByDescending(l => l.LogId)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(l => new InventoryLogItemDto(
                    l.LogId,
                    l.LogDate,
                    l.LocationId,
                    l.Location.LocationName,
                    l.Unit.ProductId,
                    l.Unit.Product.Name,
                    l.UnitId,
                    l.Unit.UnitName,
                    l.ChangeQuantity,
                    l.BalanceAfterChange,
                    l.ReasonTypeId,
                    l.ReasonType.Code,
                    l.ReasonType.Description,
                    l.OrderId.HasValue ? "ORDER" :
                    l.ReturnId.HasValue ? "ORDER_RETURN" :
                    l.PurchaseInvoiceId.HasValue ? "PURCHASE" :
                    l.PurchaseReturnId.HasValue ? "PURCHASE_RETURN" :
                    l.TransferId.HasValue ? "TRANSFER" : "ADJUSTMENT",
                    l.OrderId ?? l.ReturnId ?? l.PurchaseInvoiceId ?? l.PurchaseReturnId ?? l.TransferId,
                    l.Order != null ? l.Order.ReceiptNumber :
                    l.Return != null ? l.Return.ReturnNumber :
                    l.PurchaseInvoice != null ? l.PurchaseInvoice.InvoiceNumber :
                    l.PurchaseReturn != null ? l.PurchaseReturn.ReturnNumber :
                    l.Transfer != null ? l.Transfer.TransferNumber : null,
                    l.Notes,
                    l.CreatedByNavigation.Username
                ))
                .ToListAsync(cancellationToken);

            return new PagedResult<InventoryLogItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageNumber = pageNumber,
                PageSize = pageSize
            };
        }
    }
}