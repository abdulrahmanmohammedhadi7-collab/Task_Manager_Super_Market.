using Application.DTOs;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Inferastructure.Repositories;

public class ProductRepository : GenericRepository<Product>, IProductRepository
{
    public ProductRepository(AppDbContext dbContext) : base(dbContext)
    {
    }

    public async Task<bool> HasActiveProductsInCategoryAsync(List<int> categoryIds)
    {

        return await _dbSet.AsNoTracking()
         .AnyAsync(p => categoryIds.Contains(p.CategoryId) && p.IsActive == true);
    }

    public async Task<bool> IsValidLeafCategoryAsync(int categoryId)
    {

        return await _dbContext.Categories.AsNoTracking()
            .AnyAsync(c =>
                c.CategoryId == categoryId &&
                c.IsActive == true &&
                !c.InverseParentCategory.Any(child => child.IsActive)); // 🌟 Navigation Property حلت المشكلة بدون استعلامين
    }
    public async Task<PagedResult<ProductDetailsDto>> LoadAndSearchProductsAsync(
       string? searchTerm,
       int? categoryId,
       int? supplierId,
       bool? isActive,
       int pageNumber,
       int pageSize)
    {
        var query = _dbSet.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            string term = searchTerm.Trim();
            query = query.Where(p => p.Name.Contains(term));
        }

        if (categoryId.HasValue && categoryId.Value > 0)
            query = query.Where(p => p.CategoryId == categoryId.Value);

        if (supplierId.HasValue && supplierId.Value > 0)
            query = query.Where(p => p.SupplierId == supplierId.Value);

        if (isActive.HasValue)
            query = query.Where(p => p.IsActive == isActive.Value);

        int totalCount = await query.CountAsync();

        // التحقق من أرقام الصفحات
        pageNumber = Math.Max(1, pageNumber);
        pageSize = Math.Clamp(pageSize, 1, 100);

        int maxPage = totalCount == 0
            ? 1
            : (int)Math.Ceiling((double)totalCount / pageSize);

        if (pageNumber > maxPage)
            pageNumber = maxPage;

        var items = await query
            .OrderBy(p => p.Name)
            .ThenBy(p => p.ProductId)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new ProductDetailsDto(
                p.ProductId,
                p.Name,
                p.CategoryId,
                p.Category!.Name,
                p.SupplierId,
                p.Supplier != null ? p.Supplier.Name : null,
                p.TaxClassId,
                p.TaxClass!.ClassName,
                p.MinStockLevel,
                p.ImagePath,
                p.IsReturnable,
                p.IsQuickItem,
                p.IsActive,
                p.CreatedAt,
                p.CreatedByNavigation.Username,
                p.LastModified,
                p.UserModifiedNavigation.Username,
                p.DeactivatedDate,
                p.DeactivatedByUser != null
                    ? p.DeactivatedByUser.Username
                    : null,
                p.ProductUnits
                    .Where(u => u.IsActive)
                    .OrderBy(u => u.PiecesPerUnit)
                    .Select(u => new ProductUnitSummaryDto(
                        u.UnitId,
                        u.UnitName,
                        u.Barcode,
                        u.PiecesPerUnit,
                        u.Currency.Symbol,
                        u.SalePrice
                    ))
                    .ToArray()
            ))
            .ToListAsync();

        return new PagedResult<ProductDetailsDto>
        {
            Items = items,
            TotalCount = totalCount,
            PageNumber = pageNumber,
            PageSize = pageSize
        };
    }
    public async Task<IReadOnlyList<LowStockProductDto>> GetLowStockProductsAsync()
    {
        return await _dbSet
            .AsNoTracking()
            .Where(p => p.IsActive
                     && (p.InventoryBalances
                          .Where(ib => ib.Location.IsActive)
                          .Sum(ib => (decimal?)ib.Quantity) ?? 0m) <= p.MinStockLevel)
                   .Select(p => new LowStockProductDto(
                      p.ProductId,
                      p.Name,
                      p.MinStockLevel,
                      p.InventoryBalances
                 .Where(ib => ib.Location.IsActive)
                .Sum(ib => (decimal?)ib.Quantity) ?? 0m
                    ))
                  .OrderBy(p => p.Name)
                  .ToListAsync();
    }
}


