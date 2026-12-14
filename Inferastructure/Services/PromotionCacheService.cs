using Application.Interfaces.Models;
using Application.Interfaces.Services;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Inferastructure.Services
{
    public class PromotionCacheService : IPromotionCacheService
    {
        private readonly AppDbContext _context;
        private readonly IMemoryCache _cache;
        private readonly IDateTimeProvider _dateTime;
        private const string CACHE_KEY = "ActivePromotionsLookups";
        private static readonly SemaphoreSlim _cacheLock = new(1, 1);

        public PromotionCacheService(AppDbContext context, IMemoryCache cache, IDateTimeProvider dateTime)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
            _dateTime = dateTime;
        }

        public async Task<PromoLookupsData> GetPromotionsLookupsAsync()
        {
            // 1. المسار السريع بدون أي قفل (Fast Path)
            if (_cache.TryGetValue(CACHE_KEY, out PromoLookupsData? lookupsData) && lookupsData != null)
                return lookupsData;

            // 2. قفل خفيف يمنع Cache Stampede عند انتهاء الكاش منتصف الليل أو بعد ClearCache
            await _cacheLock.WaitAsync();
            try
            {
                if (_cache.TryGetValue(CACHE_KEY, out lookupsData) && lookupsData != null)
                    return lookupsData;

                // أ) جلب كل العروض الفعالة إدارياً مع قواعدها
                var activePromotions = await _context.Promotions
                    .AsNoTracking()
                    .Where(p => p.IsActive == true)
                    .Select(p => new CachedPromotionDto(
                        p.PromoId,
                        p.Priority,
                        p.PromoType.TypeName,
                        p.StartDate,
                        p.EndDate,
                        p.PromotionRules
                            .Where(r => r.IsActive == true)
                            .Select(r => new CachedPromoRuleDto(r.ThresholdValue, r.RewardValue))
                            .ToList()
                    ))
                    .ToListAsync();

                var activePromotionsDict = activePromotions.ToDictionary(p => p.PromoId);
                var activePromoIds = activePromotionsDict.Keys.ToList();

                // ب) جلب العناصر المشمولة (المنتجات والأقسام)
                var promoItemsList = await _context.PromotionItems
                    .AsNoTracking()
                    .Where(pi => pi.IsActive == true && activePromoIds.Contains(pi.PromoID))
                    .Select(pi => new { pi.PromoID, pi.ProductID, pi.CategoryID })
                    .ToListAsync();

                // ج) بناء الـ Lookups الجاهزة للبحث
                var productPromos = promoItemsList
                    .Where(pi => pi.ProductID is int)
                    .Select(pi => new
                    {
                        Key = pi.ProductID!.Value,
                        Promo = activePromotionsDict[pi.PromoID]
                    })
                    .ToLookup(x => x.Key, x => x.Promo);

                var categoryPromos = promoItemsList
                    .Where(pi => pi.CategoryID is int)
                    .Select(pi => new
                    {
                        Key = pi.CategoryID!.Value,
                        Promo = activePromotionsDict[pi.PromoID]
                    })
                    .ToLookup(x => x.Key, x => x.Promo);

                lookupsData = new PromoLookupsData(productPromos, categoryPromos);

                // د) حساب المدة المتبقية حتى منتصف الليل وحفظ الكاش
                TimeSpan untilMidnight = _dateTime.Today.AddDays(1) - _dateTime.Now;
                if (untilMidnight <= TimeSpan.Zero)
                    untilMidnight = TimeSpan.FromMinutes(1);

                var cacheOptions = new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = untilMidnight
                };

                _cache.Set(CACHE_KEY, lookupsData, cacheOptions);
                return lookupsData;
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