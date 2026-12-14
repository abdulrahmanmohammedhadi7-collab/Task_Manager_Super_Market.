using Application.DTOs.Categories;
using Application.Interfaces.Persistence;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Inferastructure.Repositories;


public class CategoryRepository : GenericRepository<Category>, ICategoryRepository
{
    public CategoryRepository(AppDbContext dbContext) : base(dbContext)
    {
    }
    public async Task<List<int>> GetAllDescendantCategoryIdsAsync(int categoryId)
    {
        var result = await _dbContext.Database.SqlQuery<int>($@"
    WITH CategoryTree AS (
        SELECT [CategoryID] FROM [Categories] WHERE [CategoryID] = {categoryId}
        UNION ALL
        SELECT [c].[CategoryID] FROM [Categories] c
        INNER JOIN CategoryTree ct ON [c].[ParentCategoryID] = [ct].[CategoryID]
        WHERE [c].[IsActive] = 1
    )
    SELECT [CategoryID] FROM CategoryTree;"
        ).ToListAsync();

        return result;
    }

    public async Task<List<Category>> GetCategoriesByIdsAsync(List<int> ids, bool trackChanges = false)
    {
        var query = _dbSet.AsQueryable();
        if (!trackChanges) query = query.AsNoTracking();
        return await query.Where(c => ids.Contains(c.CategoryId)).ToListAsync();
    }
    public async Task<IReadOnlyList<CategorySummaryDto>> GetLeafCategoriesAsync()
    {
        return await _dbSet
            .AsNoTracking()
            .Where(c => c.IsActive == true && !c.InverseParentCategory.Any(child => child.IsActive == true))
            .OrderBy(c => c.Name) // ✅ قبل Select
            .Select(c => new CategorySummaryDto(
                c.CategoryId,
                c.Name,
                c.ParentCategoryId))
            .ToListAsync();
    }

    public async Task<IReadOnlyList<CategoryTreeDto>> GetCategoryTreeAsync()
    {
        // 🌟 1. الفلترة في SQL: نجلب فقط 4 أعمدة (Id, Name, IsActive, ParentId)
        // هذا سيجعل استعلام SQL خفيفاً كالريشة!
        var flatList = await _dbSet
            .AsNoTracking()
            .Select(c => new
            {
                c.CategoryId,
                c.Name,
                c.IsActive,
                c.ParentCategoryId
            })
            .ToListAsync();

        // 🌟 2. بناء השجرة في الذاكرة (RAM) בسرعة الضوء (بدون Navigation Properties)

        // أ) نحول القائمة المسطحة إلى DTOs
        var allDtos = flatList.Select(c => new CategoryTreeDto(
                   c.CategoryId,
                   c.Name,
                   c.IsActive,
                    new List<CategoryTreeDto>()
                   )).ToList();

        // ب) نصنع قاموساً لسرعة البحث (O(1) Time Complexity)
        var lookup = allDtos.ToDictionary(x => x.CategoryId);

        // ج) نربط האبناء بالآباء في הذاكرة!
        var roots = new List<CategoryTreeDto>();

        foreach (var item in flatList)
        {
            var dto = lookup[item.CategoryId];

            if (item.ParentCategoryId == null)
            {
                // هذا قسم رئيسي
                roots.Add(dto);
            }
            else
            {
                // هذا قسم فرعي، نضيفه لمصفوفة أبيه
                if (lookup.TryGetValue(item.ParentCategoryId.Value, out var parentDto))
                {
                    parentDto.SubCategories.Add(dto);
                }
            }
        }

        return roots;
    }

   
}