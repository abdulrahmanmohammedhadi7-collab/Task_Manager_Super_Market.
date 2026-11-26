using Application.Common.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Inferastructure.Data;
using Application.Interfaces.Services;

namespace Inferastructure.Services
{

    public class TaxCacheService : ITaxCacheService
    {
        private readonly AppDbContext _context;
        private readonly IMemoryCache _cache;
        private const string CACHE_KEY = "ActiveTaxes";

        public TaxCacheService(AppDbContext context, IMemoryCache cache)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        }

        public async Task<Dictionary<int, TaxCacheItem>> GetActiveTaxesAsync()
        {
            // 1. محاولة جلب الضرائب من الذاكرة (RAM)
            if (!_cache.TryGetValue(CACHE_KEY, out Dictionary<int, TaxCacheItem>? taxes) || taxes == null)
            {
                // 2. إذا الكاش فارغ، جلب البيانات من الداتا بيز
                taxes = await _context.TaxRateHistories
                    .AsNoTracking()
                    .Where(t => t.IsCurrent && t.IsActive && t.TaxClass.IsActive)
                    .Select(t => new
                    {
                        TaxClassID = t.TaxClassId,
                        RatePercentage = t.RatePercentage,
                        CalculationType = t.TaxClass.CalculationType
                    })
                    .ToDictionaryAsync(
                        t => t.TaxClassID,
                        t => new TaxCacheItem(t.RatePercentage, t.CalculationType)
                    );

                // 3. تخزين النتيجة في الكاش لمدة 24 ساعة (لأن الضرائب نادراً ما تتغير)
                var cacheOptions = new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(24)
                };

                _cache.Set(CACHE_KEY, taxes, cacheOptions);
            }

            return taxes;
        }

        public void ClearCache()
        {
            _cache.Remove(CACHE_KEY); // يمسح اسعار الضرائب القديم من الرام فوراً!
        }

    }
}