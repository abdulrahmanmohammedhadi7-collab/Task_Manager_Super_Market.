using Application.Interfaces.Services;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Inferastructure.Services
{
    public class CategoryCacheService : ICategoryCacheService
    {
        private readonly AppDbContext _context;
        private static readonly SemaphoreSlim _cacheLock = new(1, 1);
        private readonly IMemoryCache _cache;
        private const string CACHE_KEY = "CategoriesTree";

        public CategoryCacheService(AppDbContext context, IMemoryCache cache)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        }

        public async Task<List<int>> GetAncestorsAndSelfAsync(int categoryId)
        {
            // 1. جلب كل الأقسام من الكاش (مع حماية النول Null-Safety)
            if (!_cache.TryGetValue(CACHE_KEY, out Dictionary<int, int?>? allCategories) || allCategories == null)
            {
                await _cacheLock.WaitAsync();
                try
                {
                    if (!_cache.TryGetValue(CACHE_KEY, out allCategories) || allCategories == null)
                    {
                        allCategories = await _context.Categories
                            .AsNoTracking()
                            .Where(c => c.IsActive)
                            .ToDictionaryAsync(c => c.CategoryId, c => c.ParentCategoryId);

                        var cacheOptions = new MemoryCacheEntryOptions
                        {
                            AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1)
                        };

                        _cache.Set(CACHE_KEY, allCategories, cacheOptions);
                    }
                }
                finally
                {
                    _cacheLock.Release();
                }
            }

            // 2. بناء مسار الآباء صعوداً
            var result = new List<int>();
            int? currentId = categoryId;

            // حماية إضافية: نضمن أن القاموس ليس null وأن المفتاح موجود
            while (currentId.HasValue &&!result.Contains(currentId.Value) && allCategories.TryGetValue(currentId.Value, out int? parentId))
            {
                result.Add(currentId.Value);
                currentId = parentId;
            }

            return result;
        }

        public void ClearCache()
        {
            _cache.Remove(CACHE_KEY);        }
    }
}