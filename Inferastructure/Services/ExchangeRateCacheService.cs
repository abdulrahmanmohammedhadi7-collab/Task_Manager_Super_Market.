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

        public ExchangeRateCacheService(AppDbContext context, IMemoryCache cache)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        }

        public async Task<Dictionary<int, decimal>> GetActiveRatesAsync()
        {
            // 1. محاولة القراءة من الرام
            if (!_cache.TryGetValue(CACHE_KEY, out Dictionary<int, decimal>? rates) || rates == null)
            {
                // 2. إذا غير موجود، استعلام سريع (Projection) من الداتا بيز
                rates = await _context.ExchangeRates
                    .AsNoTracking()
                    .Where(r => r.IsCurrent && r.IsActive && r.Currency.IsActive)
                    .ToDictionaryAsync(r => r.CurrencyId, r => r.RateToLocal);

                // 3. ضبط وقت بقاء البيانات في الرام 
                // أسعار الصرف تتغير، لهذا نضع مدة قصيرة نسبياً (مثلاً: 30 دقيقة)
                var cacheOptions = new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(8)
                };

                _cache.Set(CACHE_KEY, rates, cacheOptions);
            }

            return rates;

        }

        public void ClearCache()
        {
            _cache.Remove(CACHE_KEY); // يمسح السعر القديم من الرام فوراً!
        }
    }
}