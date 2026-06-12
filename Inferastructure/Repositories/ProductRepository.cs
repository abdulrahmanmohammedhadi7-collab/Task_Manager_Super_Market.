using Application.DTOs;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Linq;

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
        var category = await _dbContext.Categories.AsNoTracking()
                                       .FirstOrDefaultAsync(c => c.CategoryId == categoryId);
        if (category == null || category.IsActive == false) return false;

        bool hasChildren = await _dbContext.Categories.AsNoTracking()
                                         .AnyAsync(c => c.ParentCategoryId == categoryId);
        return !hasChildren;
    }

    public async Task<bool> IsProductNameUniqueAsync(string name, int? supplierId, int? excludeProductId = null)
    {

        return !await _dbContext.Products
            .AsNoTracking()
            .AnyAsync(p => p.Name == name && p.SupplierId == supplierId && p.ProductId != excludeProductId);
    }

    public async Task<IReadOnlyList<Product>> GetActiveProductsByCategoryIdAsync(int categoryId)
    {
        return await _dbContext.Products
       .AsNoTracking() 
       .Where(p => p.CategoryId == categoryId && p.IsActive == true)
       .OrderBy(p => p.Name)
       .ToListAsync();
    }

    public async Task<IReadOnlyList<Product>> GetActiveQuickItemsAsync()
    {
        return await _dbSet.AsNoTracking().Where(p => p.IsActive == true && p.IsQuickItem == true).ToListAsync();
    }

    public async Task<(IReadOnlyList<Product> Items, int TotalCount)> SearchProductsPagedAsync(
    string? searchTerm, int? supplierId, bool? isActive, int pageNumber, int pageSize)
    {
        var query = _dbContext.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .Include(p => p.Supplier)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(searchTerm))
            query = query.Where(p => p.Name.Contains(searchTerm));

        if (supplierId.HasValue)
            query = query.Where(p => p.SupplierId == supplierId.Value);

        if (isActive.HasValue)
            query = query.Where(p => p.IsActive == isActive.Value);

        int totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(p => p.Name)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return (items, totalCount);
    }

    public async Task<IReadOnlyList<Product>> GetLowStockProductsAsync()
    {
        return await _dbContext.Products
            .AsNoTracking() 
            .Include(p => p.InventoryBalances)
            .Where(p => p.IsActive == true
                  
                    && p.InventoryBalances.Sum(ib => ib.Quantity) <= p.MinStockLevel)
            .OrderBy(p => p.Name)
            .ToListAsync();
    }
    public async Task<ProductDetailsDto?> GetProductDetailsDtoAsync(int productId)
    {
        return await _dbContext.Products
            .Where(p => p.ProductId == productId)
            .Select(p => new ProductDetailsDto
            {
                ProductId = p.ProductId,
                Name = p.Name,
                CategoryId = p.CategoryId,
                CategoryName = p.Category != null ? p.Category.Name : "غير محدد",
                SupplierId = p.SupplierId,
                SupplierName = p.Supplier != null ? p.Supplier.Name : null,
                TaxClassId = p.TaxClassId,
                TaxClassName = p.TaxClass.ClassName,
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
                DeactivatedByUsername = p.DeactivatedByUser != null ? p.DeactivatedByUser.Username : null
            })
        .FirstOrDefaultAsync();
    }

    public async Task<bool> HasActiveProductsForSupplierAsync(int supplierId)
    {
        return await _dbSet.AsNoTracking()
            .AnyAsync(p => p.SupplierId == supplierId && p.IsActive == true);
    }
}
