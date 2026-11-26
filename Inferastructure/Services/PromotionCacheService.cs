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

        public PromotionCacheService(AppDbContext context, IMemoryCache cache, IDateTimeProvider dateTime)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
            _dateTime = dateTime;
        }

        public async Task<PromoLookupsData> GetPromotionsLookupsAsync()
        {
            // 1. هل القواميس مبنية وموجودة في الـ RAM؟
            if (!_cache.TryGetValue(CACHE_KEY, out PromoLookupsData? lookupsData) || lookupsData == null)
            {
                // =========================================================
                // 🌟 2. تحميل محرك العروض מن الداتا بيز (بناء الكاش) 🌟
                // =========================================================

                // أ) جلب כל العروض (الفعالة إدارياً) مع قواعدها
                // ملاحظة: لم נستخدم DateTime.Now כאן لكي لا نحبس وقتاً معيناً في الكاش
                var activePromotions = await _context.Promotions
                    .AsNoTracking()
                    .Where(p => p.IsActive == true)
                    .Select(p => new CachedPromotionDto(
                        p.PromoId,
                        p.Priority,
                        p.PromoType.TypeName,
                        p.StartDate, // נجلب التاريخ لفلترته لاحقاً في الـ Application
                        p.EndDate,
                        p.PromotionRules
                            .Where(r => r.IsActive == true)
                            .Select(r => new CachedPromoRuleDto(r.ThresholdValue, r.RewardValue))
                            .ToList()
                    ))
                    .ToListAsync();

                // تحويل العروض الفعالة إلى قاموس سريع (Key = PromoID)
                var activePromotionsDict = activePromotions.ToDictionary(p => p.PromoId);
                var activePromoIds = activePromotionsDict.Keys.ToList();

                // ب) جلب العناصر المشمولة (المنتجات والأقسام)
                var promoItemsList = await _context.PromotionItems
                    .AsNoTracking()
                    .Where(pi => pi.IsActive == true && activePromoIds.Contains(pi.PromoID))
                    .Select(pi => new { pi.PromoID, pi.ProductID, pi.CategoryID })
                    .ToListAsync();

                // =========================================================
                // 🌟 3. بناء الـ Lookups الجاهزة للبحث 🌟
                // =========================================================
                var productPromos = promoItemsList
                    .Where(pi => pi.ProductID is int id)
                    .Select(pi => new
                    {
                        Key = pi.ProductID!.Value,
                        Promo = activePromotionsDict[pi.PromoID]
                    })
                    .ToLookup(x => x.Key, x => x.Promo);

                var categoryPromos = promoItemsList
                    .Where(pi => pi.CategoryID is int id)
                    .Select(pi => new
                    {
                        Key = pi.CategoryID!.Value,
                        Promo = activePromotionsDict[pi.PromoID]
                    })
                    .ToLookup(x => x.Key, x => x.Promo);

                // 4. تجميعها في الكائن النهائي
                lookupsData = new PromoLookupsData(productPromos, categoryPromos);

                // =========================================================
                // 🌟 5. إعدادات حفظ الكاش 🌟
                // =========================================================

                // حساب المدة المتبقية حتى منتصف الليل
                TimeSpan untilMidnight = _dateTime.Today.AddDays(1) - _dateTime.Now;

                if (untilMidnight <= TimeSpan.Zero)
                    untilMidnight = TimeSpan.FromMinutes(1);

                var cacheOptions = new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = untilMidnight
                };

                _cache.Set(CACHE_KEY, lookupsData, cacheOptions);
            }

            return lookupsData;
        }

        // دالة مسح הכاش (يتم استدعاؤها من شاشة الإدارة אם أضاف المدير عرضاً جديداً)
        public void ClearCache()
        {
            _cache.Remove(CACHE_KEY);
        }
    }
}
