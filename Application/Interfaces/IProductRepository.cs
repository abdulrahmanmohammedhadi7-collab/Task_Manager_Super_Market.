using Application.DTOs;
using Domain.Entities;


namespace Application.Interfaces.Repositories
{
    public interface IProductRepository : IGenericRepository<Product>
    {
        Task<bool> HasActiveProductsInCategoryAsync(List<int> categoryIds);
        Task<bool> IsValidLeafCategoryAsync(int categoryId);
        Task<(IReadOnlyList<ProductDetailsDto> Items, int TotalCount)> LoadAndSearchProductsAsync(
            string? searchTerm, int? categoryId, int? supplierId, bool? isActive, int pageNumber, int pageSize);
        Task<IReadOnlyList<LowStockProductDto>> GetLowStockProductsAsync();
    }
}
