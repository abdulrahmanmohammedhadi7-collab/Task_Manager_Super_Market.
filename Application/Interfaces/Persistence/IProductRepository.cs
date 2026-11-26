using Application.DTOs;
using Application.Interfaces.Models;
using Domain.Entities;


namespace Application.Interfaces.Persistence
{
    public interface IProductRepository : IGenericRepository<Product>
    {
        Task<bool> HasActiveProductsInCategoryAsync(List<int> categoryIds);
        Task<bool> IsValidLeafCategoryAsync(int categoryId);
        Task<PagedResult<ProductDetailsDto>> LoadAndSearchProductsAsync(
           string? searchTerm,
           int? categoryId,
           int? supplierId,
           bool? isActive,
           int pageNumber,
           int pageSize);
        Task<IReadOnlyList<LowStockProductDto>> GetLowStockProductsAsync();
    }
}
