using Application.Common.Models;
using Application.DTOs.Application.Features.Orders.DTOs;
using Application.DTOs.Orders;
using Application.Interfaces.Models;
using Application.Interfaces.Services;
using Domain.Constants;


namespace Application.Services
{

    public class PricingAndTaxService : IPricingAndTaxService
    {
        private readonly ITaxCacheService _taxCacheService;
        private readonly ISettingsCacheService _settingsCache;

        public PricingAndTaxService(ITaxCacheService taxCacheService, ISettingsCacheService settingsCache)
        {
            _taxCacheService = taxCacheService;
            _settingsCache = settingsCache;
        }

        public async Task<Result<OrderCalculationResult>> CalculateTotalsAsync(
            List<EnrichedItemDto> promotedItems,
            Dictionary<int, decimal> activeExchangeRates)
        {
            var processedItems = new List<ProcessedOrderItem>();
            decimal totalOrderAmountYER = 0m;
            decimal totalOrderTaxYER = 0m;
            decimal totalOrderDiscountYER = 0m;
            decimal totalOrderCostYER = 0m;

            // 1. جلب أسعار الضرائب الفعالة من الكاش
            var activeTaxes = await _taxCacheService.GetActiveTaxesAsync();

            if (activeTaxes == null || activeTaxes.Count == 0)
                return Result<OrderCalculationResult>.Failure("خطأ نظام خطير: لا توجد فئات ضريبية مفعلة في قاعدة البيانات!");

            // 2. معالجة كل صنف بمبدأ Zero-Trust
            foreach (var item in promotedItems)
            {
                if (item.CurrentCost <= 0m)
                {
                    return Result<OrderCalculationResult>.Failure($"الصنف رقم {item.UnitId} ليس له سعر تكلفة مسجل في النظام. لا يمكن إتمام البيع.");
                }

                if (!activeTaxes.TryGetValue(item.TaxClassID, out var taxInfo))
                {
                    return Result<OrderCalculationResult>.Failure(
                        $"الصنف رقم {item.UnitId} ينتمي لفئة ضريبية ليس لها سعر مُفعل حالياً.");
                }

                decimal actualUnitPrice = item.SalePrice;
                if (actualUnitPrice <= 0m)
                {
                    return Result<OrderCalculationResult>.Failure(
                        $"الصنف رقم {item.UnitId} غير مسعّر في النظام (سعره 0). يرجى مراجعة إدارة المخزون.");
                }

                decimal exchangeRate = item.CurrencyID != CurrencyConsts.YER ? activeExchangeRates[item.CurrencyID] : 1m;

                // حساب القيمة الإجمالية (الخام والمقربة)
                decimal rawMaxLineValueYER = item.Quantity * actualUnitPrice * exchangeRate;
                decimal grossItemValueYER = MoneyCalculator.RoundDecimal(rawMaxLineValueYER);

                // حماية سقف الخصم (لمنع القيمة السالبة وحماية قيد CK_Discount_Valid في SQL)
                decimal totalItemDiscountYER = MoneyCalculator.RoundDecimal(item.PromoDiscountBaseYER);
                if (totalItemDiscountYER < 0m) totalItemDiscountYER = 0m;

                decimal maxAllowedDiscount = Math.Min(grossItemValueYER, rawMaxLineValueYER);
                if (totalItemDiscountYER > maxAllowedDiscount)
                    totalItemDiscountYER = maxAllowedDiscount;

                // التكلفة باليمني
                decimal itemCostBaseYER = MoneyCalculator.RoundDecimal(item.Quantity * item.CurrentCost);

                // قيمة الصنف قبل الضريبة وبعد الخصم
                decimal itemValueBeforeTaxYER = Math.Max(0m, grossItemValueYER - totalItemDiscountYER);

                // حساب الضريبة
                decimal taxAmountYER = 0m;
                if (item.TaxCalculationType == TaxCalculationTypes.Percentage)
                {
                    taxAmountYER = MoneyCalculator.RoundDecimal(itemValueBeforeTaxYER * (taxInfo.RatePercentage / 100m));
                }
                else if (item.TaxCalculationType == TaxCalculationTypes.Fixed)
                {
                    taxAmountYER = MoneyCalculator.RoundDecimal(item.Quantity * taxInfo.RatePercentage * exchangeRate);
                }

                // الصافي والربح
                decimal subTotalBaseYER = itemValueBeforeTaxYER + taxAmountYER;
                decimal profitAmountYER = itemValueBeforeTaxYER - itemCostBaseYER;
                bool isFreeItem = totalItemDiscountYER >= grossItemValueYER;

                processedItems.Add(new ProcessedOrderItem(
                    UnitId: item.UnitId,
                    ProductId: item.ProductID,
                    PiecesPerUnit: item.PiecesPerUnit,
                    Quantity: item.Quantity,
                    UnitPrice: item.SalePrice,
                    UnitCost: item.CurrentCost,
                    CurrencyId: item.CurrencyID,
                    ExchangeRate: exchangeRate,
                    DiscountAmount: totalItemDiscountYER,
                    IsFreeItem: isFreeItem,
                    IsReturnable: item.IsReturnable,
                    PromoId: item.AppliedPromoID,
                    TaxClassId: item.TaxClassID,
                    TaxTypeSnapshot: item.TaxCalculationType,
                    TaxValueSnapshot: taxInfo.RatePercentage,
                    TaxAmountYER: taxAmountYER,
                    SubTotalBaseYER: subTotalBaseYER,
                    ProfitAmountYER: profitAmountYER
                ));

                totalOrderDiscountYER += totalItemDiscountYER;
                totalOrderTaxYER += taxAmountYER;
                totalOrderAmountYER += subTotalBaseYER;
                totalOrderCostYER += itemCostBaseYER;
            }

            // 3. الجبر المحاسبي الآلي لأقرب 100 ريال (يُنفّذ فقط إذا كان مفعلاً من شاشة الإعدادات)
            bool enableRounding100 = await _settingsCache.GetBoolAsync(SettingKeys.EnableRounding100, true);

            if (enableRounding100)
            {
                var (roundedOrderAmountYER, roundingDifferenceYER) = MoneyCalculator.RoundToNearestDenomination(totalOrderAmountYER);

                if (roundingDifferenceYER < 0m && processedItems.Count > 0)
                {
                    decimal remainingDiscountToDistribute = Math.Abs(roundingDifferenceYER);

                    var candidateIndices = processedItems
                        .Select((item, index) => new { item, index })
                        .Where(x => !x.item.IsFreeItem && x.item.SubTotalBaseYER > 0m)
                        .OrderByDescending(x => x.item.SubTotalBaseYER)
                        .Select(x => x.index)
                        .ToList();

                    foreach (int idx in candidateIndices)
                    {
                        if (remainingDiscountToDistribute <= 0m) break;

                        var target = processedItems[idx];
                        decimal rawLineGross = target.Quantity * target.UnitPrice * target.ExchangeRate;
                        decimal maxExtraDiscountByConstraint = Math.Max(0m, rawLineGross - target.DiscountAmount);
                        decimal maxExtraDiscountBySubTotal = target.SubTotalBaseYER;
                        decimal absorbable = Math.Min(remainingDiscountToDistribute, Math.Min(maxExtraDiscountByConstraint, maxExtraDiscountBySubTotal));

                        if (absorbable <= 0m) continue;

                        processedItems[idx] = target with
                        {
                            DiscountAmount = target.DiscountAmount + absorbable,
                            SubTotalBaseYER = target.SubTotalBaseYER - absorbable,
                            ProfitAmountYER = target.ProfitAmountYER - absorbable
                        };

                        totalOrderDiscountYER += absorbable;
                        remainingDiscountToDistribute -= absorbable;
                    }
                }
                else if (roundingDifferenceYER > 0m && processedItems.Count > 0)
                {
                    int largestIdx = processedItems
                        .Select((item, index) => new { item, index })
                        .OrderByDescending(x => x.item.SubTotalBaseYER)
                        .First().index;

                    var target = processedItems[largestIdx];
                    processedItems[largestIdx] = target with
                    {
                        SubTotalBaseYER = target.SubTotalBaseYER + roundingDifferenceYER,
                        ProfitAmountYER = target.ProfitAmountYER + roundingDifferenceYER
                    };
                }

                totalOrderAmountYER = roundedOrderAmountYER;
            }

            var resultData = new OrderCalculationResult(
                TotalAmountYER: totalOrderAmountYER,
                TotalTaxAmountYER: totalOrderTaxYER,
                TotalDiscountAmountYER: totalOrderDiscountYER,
                TotalCostYER: totalOrderCostYER,
                ProcessedItems: processedItems
            );

            return Result<OrderCalculationResult>.Success(resultData);
        }
    }

}
