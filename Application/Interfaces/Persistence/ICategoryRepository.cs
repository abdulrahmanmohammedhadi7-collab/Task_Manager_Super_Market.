using Application.DTOs.Categories;
using Domain.Entities;

namespace Application.Interfaces.Persistence;

public interface ICategoryRepository : IGenericRepository<Category>
{
    Task<List<int>> GetAllDescendantCategoryIdsAsync(int categoryId);
    Task<List<Category>> GetCategoriesByIdsAsync(List<int> ids, bool trackChanges = false);
    Task<IReadOnlyList<CategorySummaryDto>> GetLeafCategoriesAsync();
    Task<IReadOnlyList<CategoryTreeDto>> GetCategoryTreeAsync();



}
