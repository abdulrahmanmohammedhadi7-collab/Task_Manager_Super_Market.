using Application.Interfaces;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Inferastructure.Repositories;


public class CategoryRepository : GenericRepository<Category>, ICategoryRepository
{
    public CategoryRepository(AppDbContext dbContext) : base(dbContext)
    {
    }
    public async Task<bool> IsNameUniqueAsync(string name, int? parentCategoryId, int? excludeCategoryId = null)
    {

        bool exists = await _dbSet.AnyAsync(c => c.Name == name && c.ParentCategoryId == parentCategoryId && c.CategoryId != excludeCategoryId);
        return !exists;
    }

    public async Task<List<int>> GetAllDescendantCategoryIdsAsync(int categoryId)
    {

        // هنا נستخدم FormattableString ($"") وهو آمن جداً ضد الـ SQL Injection
        var result = await _dbContext.Database.SqlQuery<int>($@"
        WITH CategoryTree AS (
            SELECT CategoryID FROM Categories WHERE CategoryID = {categoryId}
            UNION ALL
            SELECT c.CategoryID FROM Categories c
            INNER JOIN CategoryTree ct ON c.ParentCategoryID = ct.CategoryID
            WHERE c.IsActive = 1
        )
        SELECT CategoryID FROM CategoryTree;"
        ).ToListAsync();

        return result;
    }

    public async Task<List<Category>> GetCategoriesByIdsAsync(List<int> ids, bool trackChanges = false)
    {

        var query = _dbSet.AsQueryable();

        if (!trackChanges)
        {
            query = query.AsNoTracking();
        }

        return await query
            .Where(c => ids.Contains(c.CategoryId))
            .ToListAsync();
    }

    public async Task<IReadOnlyList<Category>> GetLeafCategoriesAsync()
    {
        return await _dbSet
          .AsNoTracking()
          .Where(c => c.IsActive == true && !c.InverseParentCategory.Any(child => child.IsActive == true))
          .ToListAsync();
    }

    public async Task<IReadOnlyList<Category>> GetCategoryTreeAsync()
    {
     
        var allCategories = await _dbSet.ToListAsync();
      
        var roots = allCategories.Where(c => c.ParentCategoryId == null).ToList();

        return roots;
    }

    public async Task<IReadOnlyList<Category>> GetActiveRootCategoriesAsync()
    {
        return await _dbSet.AsNoTracking()
               .Where(c => c.ParentCategoryId == null && c.IsActive == true)
               .ToListAsync();
    }

    public async Task<IReadOnlyList<Category>> GetActiveSubCategoriesAsync(int parentId)
    {
        return await _dbSet.AsNoTracking()
       .Where(c => c.ParentCategoryId == parentId && c.IsActive == true)
       .ToListAsync();
    }

    public async Task<IReadOnlyList<Category>> GetDeactivatedCategoriesAsync()
    {
        return await _dbSet.AsNoTracking()
        .Where(c => c.IsActive == false)
        .ToListAsync();
    }

   
}