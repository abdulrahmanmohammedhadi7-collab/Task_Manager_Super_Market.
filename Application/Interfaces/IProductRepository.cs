using Application.DTOs;
using Domain.Entities;


namespace Application.Interfaces.Repositories
{
    public interface IProductRepository : IGenericRepository<Product>
    {
        Task<bool> HasActiveProductsInCategoryAsync(List<int> categoryIds);
        Task<bool> IsProductNameUniqueAsync(string name, int? supplierId, int? excludeProductId = null);
        Task<bool> IsValidLeafCategoryAsync(int categoryId);
        Task<IReadOnlyList<Product>> GetActiveProductsByCategoryIdAsync(int categoryId);
        Task<IReadOnlyList<Product>> GetActiveQuickItemsAsync();
        Task<(IReadOnlyList<Product> Items, int TotalCount)> SearchProductsPagedAsync(
            string? searchTerm, int? supplierId, bool? isActive, int pageNumber, int pageSize);
        Task<IReadOnlyList<Product>> GetLowStockProductsAsync();
        Task<ProductDetailsDto?> GetProductDetailsDtoAsync(int productId);
        Task<bool> HasActiveProductsForSupplierAsync(int supplierId);
    }
}
