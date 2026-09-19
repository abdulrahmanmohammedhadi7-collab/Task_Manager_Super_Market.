using Application.DTOs;
using Application.Interfaces.Repositories;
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
                !c.InverseParentCategory.Any()); // 🌟 Navigation Property حلت المشكلة بدون استعلامين
    }
    public async Task<(IReadOnlyList<ProductDetailsDto> Items, int TotalCount)> LoadAndSearchProductsAsync(
       string? searchTerm, int? categoryId, int? supplierId, bool? isActive, int pageNumber, int pageSize)
    {
        var query = _dbSet.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(searchTerm))
            query = query.Where(p => p.Name.Contains(searchTerm));

        if (categoryId.HasValue)
            query = query.Where(p => p.CategoryId == categoryId.Value);

        if (supplierId.HasValue)
            query = query.Where(p => p.SupplierId == supplierId.Value);

        if (isActive.HasValue)
            query = query.Where(p => p.IsActive == isActive.Value);

        int totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(p => p.Name)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new ProductDetailsDto
            {
                ProductId = p.ProductId,
                Name = p.Name,
                CategoryName = p.Category!.Name,
                SupplierName = p.Supplier != null ? p.Supplier.Name : null,
                TaxClassId = p.TaxClassId,
                TaxClassName = p.TaxClass!.ClassName,
                MinStockLevel = p.MinStockLevel,
                ImagePath = p.ImagePath,
                IsReturnable = p.IsReturnable,
                IsQuickItem = p.IsQuickItem,
                IsActive = p.IsActive,
                CreatedAt = p.CreatedAt,
                CreatedByUsername = p.CreatedByNavigation.Username,
                LastModified = p.LastModified,
                ModifiedByUsername = p.UserModifiedNavigation.Username,
                DeactivatedDate = p.DeactivatedDate,
                DeactivatedByUsername = p.DeactivatedByUser != null ? p.DeactivatedByUser.Username : null,
                Units = p.ProductUnits
                         .Where(u => u.IsActive == true)
                         .Select(u => new ProductUnitSummaryDto
                         {
                             UnitId = u.UnitId,
                             UnitName = u.UnitName,
                             Barcode = u.Barcode,
                             PiecesPerUnit = u.PiecesPerUnit,
                             CurrencySymbol = u.Currency.Symbol,
                             SalePrice = u.SalePrice
                         }).ToArray()

            })
            .ToListAsync();

        return (items, totalCount);
    }

    public async Task<IReadOnlyList<LowStockProductDto>> GetLowStockProductsAsync()
    {
        return await _dbSet
            .AsNoTracking()
            .Where(p => p.IsActive == true && p.InventoryBalances.Sum(ib => ib.Quantity) <= p.MinStockLevel)
            .Select(p => new LowStockProductDto
            {
                ProductId = p.ProductId,
                Name = p.Name,
                MinStockLevel = p.MinStockLevel,
                CurrentTotalQuantity = p.InventoryBalances.Sum(ib => ib.Quantity)
            })
            .OrderBy(p => p.Name)
            .ToListAsync();
    }

}
