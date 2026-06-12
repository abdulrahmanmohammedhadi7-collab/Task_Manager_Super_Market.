using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Domain.Entities;

namespace Application.Interfaces;

public interface ICategoryRepository : IGenericRepository<Category>
{
    Task<bool> IsNameUniqueAsync(string name, int? parentCategoryId,int? excludeCategoryId = null);
    Task<List<int>> GetAllDescendantCategoryIdsAsync(int categoryId);
    Task<List<Category>> GetCategoriesByIdsAsync(List<int> ids, bool trackChanges = false);
    Task<IReadOnlyList<Category>> GetLeafCategoriesAsync();
    Task<IReadOnlyList<Category>> GetCategoryTreeAsync();
    Task<IReadOnlyList<Category>> GetActiveRootCategoriesAsync();
    Task<IReadOnlyList<Category>> GetActiveSubCategoriesAsync(int parentId);
    Task<IReadOnlyList<Category>> GetDeactivatedCategoriesAsync();


}
