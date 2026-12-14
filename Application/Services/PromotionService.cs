using Application.Common.Models;
using Application.DTOs.Application.Features.Orders.DTOs;
using Application.Interfaces.Models;
using Application.Interfaces.Services;
using Domain.Constants;


namespace Application.Services
{
    public class PromotionService : IPromotionService
    {
        private readonly ICategoryCacheService _categoryCache;
        private readonly IPromotionCacheService _promoCache;
        private readonly IDateTimeProvider _dateTime;

        public PromotionService(IPromotionCacheService promoCache, ICategoryCacheService categoryCache, IDateTimeProvider dateTime)
        {
            _promoCache = promoCache;
            _categoryCache = categoryCache;
            _dateTime = dateTime;
        }

        public async Task<Result<List<EnrichedItemDto>>> ApplyPromotionsAsync(
            List<EnrichedItemDto> items,
            Dictionary<int, decimal> activeExchangeRates)
        {
            var promotedItems = new List<EnrichedItemDto>();

            // =========================================================
            // 🌟 1. تحميل محرك العروض من الـ Cache
            // =========================================================
            var promoData = await _promoCache.GetPromotionsLookupsAsync();
            var productPromos = promoData.ProductPromos;
            var categoryPromos = promoData.CategoryPromos;

            // =========================================================
            // 🌟 2. تجهيز أجداد الأقسام للبحث الهرمي (من الـ Cache)
            // =========================================================
            var distinctCategoryIds = items.Select(u => u.CategoryID).Distinct().ToList();
            var categoryAncestorsDict = new Dictionary<int, List<int>>();

            foreach (var catId in distinctCategoryIds)
            {
                categoryAncestorsDict[catId] = await _categoryCache.GetAncestorsAndSelfAsync(catId);
            }

            // =========================================================
            // 🌟 3. معالجة الأصناف وتطبيق العروض
            // =========================================================
            var now = _dateTime.Now;

            foreach (var item in items)
            {
                decimal exchangeRate = item.CurrencyID != CurrencyConsts.YER ? activeExchangeRates[item.CurrencyID] : 1m;
                decimal totalItemValueYER = item.Quantity * item.SalePrice * exchangeRate;

                decimal promoDiscountBaseYER = 0;
                int? appliedPromoID = null;

                // أ) تجميع العروض التي قد يستفيد منها هذا الصنف
                var eligiblePromos = new List<CachedPromotionDto>();

                if (productPromos.Contains(item.ProductID))
                {
                    eligiblePromos.AddRange(productPromos[item.ProductID]);
                }

                if (categoryAncestorsDict.TryGetValue(item.CategoryID, out var ancestors))
                {
                    foreach (var catId in ancestors)
                    {
                        if (categoryPromos.Contains(catId))
                        {
                            eligiblePromos.AddRange(categoryPromos[catId]);
                        }
                    }
                }

                // ب) اختيار العرض الفائز (حل النزاعات والتكرار)
                if (eligiblePromos.Any())
                {
                    var winningPromo = eligiblePromos
                        .DistinctBy(p => p.PromoId)
                        .Where(p => p.StartDate <= now && p.EndDate >= now)
                        .Select(promo => new
                        {
                            Promo = promo,
                            BestRule = promo.Rules
                                .Where(r => item.Quantity >= r.ThresholdValue)
                                .OrderByDescending(r => r.ThresholdValue)
                                .FirstOrDefault()
                        })
                        .Where(x => x.BestRule != null)
                        .Select(x => new
                        {
                            x.Promo,
                            x.BestRule,
                            TempDiscount = CalculateDiscount(
                                x.Promo.PromoTypeName,
                                x.BestRule!.ThresholdValue,
                                x.BestRule.RewardValue,
                                item.Quantity,
                                item.SalePrice,
                                exchangeRate)
                        })
                        // ✅ 2. استبعاد أي عرض ينتج عنه خصم صفري (يحل ثغرة الـ BOGO غير المكتمل)
                        .Where(x => x.TempDiscount > 0)
                        .OrderBy(x => x.Promo.Priority)
                        .ThenByDescending(x => x.TempDiscount)
                        .FirstOrDefault();

                    // ✅ 3. دمج الفحص والاعتماد في بلوك واحد نظيف
                    if (winningPromo is not null && winningPromo.BestRule is not null)
                    {
                        // حماية: نسبة الخصم لا تتجاوز 100%
                        if (winningPromo.Promo.PromoTypeName == PromoTypes.PercentDiscount && winningPromo.BestRule.RewardValue > 100)
                        {
                            return Result<List<EnrichedItemDto>>.Failure($"قاعدة العرض {winningPromo.Promo.PromoId} غير صالحة. النسبة أكبر من 100%.");
                        }

                        promoDiscountBaseYER = Math.Min(winningPromo.TempDiscount, totalItemValueYER);
                        appliedPromoID = winningPromo.Promo.PromoId;
                    }
                }

                // ج) إضافة السطر مع قيم العروض الجديدة لسلة المخرجات
                promotedItems.Add(item with
                {
                    PromoDiscountBaseYER = MoneyCalculator.RoundDecimal(promoDiscountBaseYER),
                    AppliedPromoID = appliedPromoID
                });
            }

            return Result<List<EnrichedItemDto>>.Success(promotedItems);
        }

        private decimal CalculateDiscount(string type, decimal threshold, decimal reward, decimal qty, decimal price, decimal rate)
        {
            if (type == PromoTypes.PercentDiscount)
                return (qty * price * rate) * (reward / 100m);

            if (type == PromoTypes.FixedDiscount)
                return reward; // القيمة دائماً بالريال اليمني (العملة الأساسية)

            if (type == PromoTypes.BOGO)
            {
                if (threshold <= 0m || reward <= 0m) return 0m;
                return Math.Floor(qty / (threshold + reward)) * reward * price * rate;
            }

            return 0;
        }
    }
}