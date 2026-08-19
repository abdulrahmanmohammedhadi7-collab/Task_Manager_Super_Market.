using Application.DTOs;
using Domain.Entities;


namespace Application.Interfaces.Repositories
{
    public interface IProductRepository : IGenericRepository<Product>
    {
        Task<bool> HasActiveProductsInCategoryAsync(List<int> categoryIds);
        Task<bool> IsValidLeafCategoryAsync(int categoryId);
        Task<(IReadOnlyList<ProductAdminDto> Items, int TotalCount)> SearchProductsPagedAsync(
            string? searchTerm, int? supplierId, bool? isActive, int pageNumber, int pageSize);
        Task<IReadOnlyList<LowStockProductDto>> GetLowStockProductsAsync();
    }
}
