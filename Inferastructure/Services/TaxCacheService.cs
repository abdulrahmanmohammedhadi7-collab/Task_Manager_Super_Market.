using Application.Common.Models;
using Application.Interfaces.Services;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Inferastructure.Services
{
    public class TaxCacheService : ITaxCacheService
    {
        private readonly AppDbContext _context;
        private readonly IMemoryCache _cache;
        private const string CACHE_KEY = "ActiveTaxes";
        private static readonly SemaphoreSlim _cacheLock = new(1, 1);

        public TaxCacheService(AppDbContext context, IMemoryCache cache)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        }

        public async Task<Dictionary<int, TaxCacheItem>> GetActiveTaxesAsync()
        {
            if (_cache.TryGetValue(CACHE_KEY, out Dictionary<int, TaxCacheItem>? taxes) && taxes != null)
                return taxes;

            await _cacheLock.WaitAsync();
            try
            {
                if (_cache.TryGetValue(CACHE_KEY, out taxes) && taxes != null)
                    return taxes;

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

                var cacheOptions = new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(24)
                };

                _cache.Set(CACHE_KEY, taxes, cacheOptions);
                return taxes;
            }
            finally
            {
                _cacheLock.Release();
            }
        }

        public void ClearCache()
        {
            _cache.Remove(CACHE_KEY);
        }
    }
}