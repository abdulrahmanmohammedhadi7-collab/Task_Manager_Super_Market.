using Application.Interfaces.Services;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Inferastructure.Services
{
    public class ExchangeRateCacheService : IExchangeRateCacheService
    {
        private readonly AppDbContext _context;
        private readonly IMemoryCache _cache;
        private const string CACHE_KEY = "ActiveExchangeRates";
        private static readonly SemaphoreSlim _cacheLock = new(1, 1);

        public ExchangeRateCacheService(AppDbContext context, IMemoryCache cache)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        }

        public async Task<Dictionary<int, decimal>> GetActiveRatesAsync()
        {
            // 1. مسار سريع بدون قفل (Fast Path)
            if (_cache.TryGetValue(CACHE_KEY, out Dictionary<int, decimal>? rates) && rates != null)
                return rates;

            // 2. حماية ضد Cache Stampede عند انتهاء الكاش أو مسحه
            await _cacheLock.WaitAsync();
            try
            {
                if (_cache.TryGetValue(CACHE_KEY, out rates) && rates != null)
                    return rates;

                rates = await _context.ExchangeRates
                    .AsNoTracking()
                    .Where(r => r.IsCurrent && r.IsActive && r.Currency.IsActive)
                    .ToDictionaryAsync(r => r.CurrencyId, r => r.RateToLocal);

                var cacheOptions = new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(8)
                };

                _cache.Set(CACHE_KEY, rates, cacheOptions);
                return rates;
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