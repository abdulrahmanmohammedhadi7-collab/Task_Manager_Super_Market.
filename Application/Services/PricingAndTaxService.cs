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
            // =========================================================================
            // القسم 1: التحقق الأولي من المدخلات وجلب كاش الضرائب (Guards & Setup)
            // =========================================================================

            // التحقق من أن قائمة الأصناف ليست فارغة أو null لمنع حدوث استثناء أو فاتورة فارغة
            if (promotedItems == null || promotedItems.Count == 0)
                return Result<OrderCalculationResult>.Failure("لا توجد أصناف لحساب إجمالي الفاتورة.");

            // جلب قاموس الفئات الضريبية الفعالة من الكاش (المفتاح هو TaxClassID)
            var activeTaxes = await _taxCacheService.GetActiveTaxesAsync();

            // التحقق من وجود فئات ضريبية مفعلة في النظام قبل بدء أي حسابات
            if (activeTaxes == null || activeTaxes.Count == 0)
                return Result<OrderCalculationResult>.Failure("خطأ نظام خطير: لا توجد فئات ضريبية مفعلة في قاعدة البيانات!");

            // تهيئة قائمة الأصناف المعالجة التي ستحمل الحسابات الموثوقة لكل سطر
            var processedItems = new List<ProcessedOrderItem>();

            // متغيرات تجميعية لإجماليات الفاتورة بالعملة الأساسية (الريال اليمني)
            decimal totalOrderAmountYER = 0m;   // صافي الفاتورة المطلوب من العميل
            decimal totalOrderTaxYER = 0m;      // مجموع الضرائب لكل الأصناف
            decimal totalOrderDiscountYER = 0m; // مجموع الخصومات لكل الأصناف
            decimal totalOrderCostYER = 0m;     // مجموع التكلفة لكل الأصناف

            // =========================================================================
            // القسم 2: معالجة وحساب كل صنف على حدة (Pricing, Discount, Tax & Profit)
            // =========================================================================

            // المرور على كل صنف قادم من مرحلة العروض لحساب قيمه المالية بدقة
            foreach (var item in promotedItems)
            {
                // التأكد أن الكمية المباعة أكبر من الصفر لمنع قيم سالبة أو صفرية
                if (item.Quantity <= 0m)
                    return Result<OrderCalculationResult>.Failure($"كمية الصنف رقم {item.UnitId} يجب أن تكون أكبر من الصفر.");

                // التأكد أن للصنف تكلفة مسجلة أكبر من الصفر لحساب الأرباح بدقة
                if (item.CurrentCost <= 0m)
                    return Result<OrderCalculationResult>.Failure($"الصنف رقم {item.UnitId} ليس له سعر تكلفة مسجل في النظام. لا يمكن إتمام البيع.");

                // التأكد أن الفئة الضريبية المرتبطة بالصنف موجودة ومفعلة في الكاش
                if (!activeTaxes.TryGetValue(item.TaxClassID, out var taxInfo))
                    return Result<OrderCalculationResult>.Failure($"الصنف رقم {item.UnitId} ينتمي لفئة ضريبية ليس لها سعر مُفعل حالياً.");

                // قراءة سعر البيع الموثوق من قاعدة البيانات والتحقق أنه أكبر من الصفر
                decimal actualUnitPrice = item.SalePrice;
                if (actualUnitPrice <= 0m)
                    return Result<OrderCalculationResult>.Failure($"الصنف رقم {item.UnitId} غير مسعّر في النظام (سعره 0). يرجى مراجعة إدارة المخزون.");

                // تحديد سعر الصرف: إذا كانت العملة يمنياً فالصرف = 1، وإلا نجلبه بأمان من القاموس
                decimal exchangeRate = 1m;
                if (item.CurrencyID != CurrencyConsts.YER)
                {
                    // حماية ضد عدم وجود سعر صرف للعملة الأجنبية أو كونه صفراً/سالباً
                    if (activeExchangeRates == null || !activeExchangeRates.TryGetValue(item.CurrencyID, out exchangeRate) || exchangeRate <= 0m)
                        return Result<OrderCalculationResult>.Failure($"لا يوجد سعر صرف مفعل وصالح لعملة الصنف رقم {item.UnitId}.");
                }

                // حساب القيمة الإجمالية الخام للسطر باليمني (الكمية × السعر × سعر الصرف)
                decimal rawMaxLineValueYER = item.Quantity * actualUnitPrice * exchangeRate;

                // تقريب إجمالي السطر باليمني لخانتين عشريتين وفق سياسة التقريب الموحدة
                decimal grossItemValueYER = MoneyCalculator.RoundDecimal(rawMaxLineValueYER);

                // تقريب الخصم الترويجي القادم للصنف لخانتين عشريتين
                decimal totalItemDiscountYER = MoneyCalculator.RoundDecimal(item.PromoDiscountBaseYER);

                // حماية ضد الخصم السالب: أي خصم أقل من صفر يُعاد إلى صفر
                if (totalItemDiscountYER < 0m)
                    totalItemDiscountYER = 0m;

                // حساب الحد الأقصى المسموح للخصم بخانتين عشريتين دون تجاوز القيمة الخام (لحماية قيد SQL CK_Discount_Valid)
                decimal maxAllowedByRawFloor = Math.Floor(rawMaxLineValueYER * 100m) / 100m;
                decimal maxAllowedDiscount = Math.Min(grossItemValueYER, maxAllowedByRawFloor);

                // قصّ الخصم عند السقف المسموح لمنع أن يصبح صافي الصنف سالباً
                if (totalItemDiscountYER > maxAllowedDiscount)
                    totalItemDiscountYER = maxAllowedDiscount;

                // حساب إجمالي التكلفة باليمني (بافتراض أن CurrentCost مخزنة باليمني كمعيار ERP)
                decimal itemCostBaseYER = MoneyCalculator.RoundDecimal(item.Quantity * item.CurrentCost);

                // حساب قيمة الصنف الخاضعة للضريبة بعد طرح الخصم (مع ضمان عدم النزول تحت الصفر)
                decimal itemValueBeforeTaxYER = Math.Max(0m, grossItemValueYER - totalItemDiscountYER);

                // تحديد ما إذا كان الصنف مجانياً بالكامل (عندما يغطي الخصم كامل قيمة الصنف)
                bool isFreeItem = itemValueBeforeTaxYER == 0m;

                // تهيئة قيمة الضريبة باليمني بصفر (وتبقى صفراً إذا كان الصنف مجانياً بالكامل)
                decimal taxAmountYER = 0m;
                if (!isFreeItem)
                {
                    // إذا كانت الضريبة نسبة مئوية: تُحسب على القيمة الصافية بعد الخصم
                    if (item.TaxCalculationType == TaxCalculationTypes.Percentage)
                    {
                        taxAmountYER = MoneyCalculator.RoundDecimal(itemValueBeforeTaxYER * (taxInfo.RatePercentage / 100m));
                    }
                    // إذا كانت الضريبة مبلغاً ثابتاً: تُضرب الكمية × القيمة الثابتة × سعر الصرف
                    else if (item.TaxCalculationType == TaxCalculationTypes.Fixed)
                    {
                        taxAmountYER = MoneyCalculator.RoundDecimal(item.Quantity * taxInfo.RatePercentage * exchangeRate);
                    }
                }

                // حساب الإجمالي النهائي للسطر باليمني (القيمة بعد الخصم + الضريبة)
                decimal subTotalBaseYER = itemValueBeforeTaxYER + taxAmountYER;

                // حساب صافي ربح السطر باليمني (صافي المبيعات قبل الضريبة - التكلفة)
                decimal profitAmountYER = itemValueBeforeTaxYER - itemCostBaseYER;

                // إضافة السطر الموثوق بجميع تفاصيله ولقطاته (Snapshots) إلى القائمة النهائية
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
                    TaxClassId: item.TaxClassID,
                    IsFreeItem: isFreeItem,
                    IsReturnable: item.IsReturnable,
                    PromoId: item.AppliedPromoID,
                    TaxTypeSnapshot: item.TaxCalculationType,
                    TaxValueSnapshot: taxInfo.RatePercentage,
                    TaxAmountYER: taxAmountYER,
                    SubTotalBaseYER: subTotalBaseYER,
                    ProfitAmountYER: profitAmountYER
                ));

                // تحديث المجاميع الكلية للفاتورة بقيم هذا السطر
                totalOrderDiscountYER += totalItemDiscountYER;
                totalOrderTaxYER += taxAmountYER;
                totalOrderAmountYER += subTotalBaseYER;
                totalOrderCostYER += itemCostBaseYER;
            }

            // =========================================================================
            // القسم 3: الجبر المحاسبي الآلي لأقرب 100 ريال وتوزيع الفارق على الأصناف
            // =========================================================================

            // قراءة إعداد تفعيل الجبر الآلي لأقرب 100 ريال من الكاش (الافتراضي: مفعل true)
            bool enableRounding100 = await _settingsCache.GetBoolAsync(SettingKeys.EnableRounding100, true);

            // تنفيذ الجبر المحاسبي فقط إذا كان مفعلاً في الإعدادات وكان إجمالي الفاتورة أكبر من صفر
            if (enableRounding100 && totalOrderAmountYER > 0m)
            {
                // حساب المبلغ المجبور وفارق التقريب (موجب للرفع أو سالب للتخفيض)
                var (_, roundingDifferenceYER) = MoneyCalculator.RoundToNearestDenomination(totalOrderAmountYER);

                // حالة التخفيض (الفارق سالب): نوزع الفارق كخصم إضافي على الأصناف غير المجانية
                if (roundingDifferenceYER < 0m)
                {
                    // تحويل الفارق السالب إلى قيمة موجبة تمثل الخصم المطلوب توزيعه
                    decimal remainingDiscountToDistribute = Math.Abs(roundingDifferenceYER);

                    // ترتيب فهارس الأصناف غير المجانية ذات القيمة الموجبة تنازلياً من الأكبر للأصغر
                    var candidateIndices = processedItems
                        .Select((item, index) => new { item, index })
                        .Where(x => !x.item.IsFreeItem && x.item.SubTotalBaseYER > 0m)
                        .OrderByDescending(x => x.item.SubTotalBaseYER)
                        .Select(x => x.index)
                        .ToList();

                    // توزيع خصم الجبر على الأصناف المرشحة حتى يمتص الفارق بالكامل
                    foreach (int idx in candidateIndices)
                    {
                        // التوقف فور انتهاء كامل مبلغ الفارق المطلوب توزيعه
                        if (remainingDiscountToDistribute <= 0m) break;

                        // جلب السطر المستهدف لتعديله
                        var target = processedItems[idx];

                        // حساب الحد الأقصى الخام للسطر بخانتين عشريتين لحماية قيد الخصم في قاعدة البيانات
                        decimal rawLineGrossFloor = Math.Floor(target.Quantity * target.UnitPrice * target.ExchangeRate * 100m) / 100m;

                        // حساب أقصى خصم إضافي مسموح به وفق قيد القيمة الإجمالية
                        decimal maxExtraDiscountByConstraint = Math.Max(0m, rawLineGrossFloor - target.DiscountAmount);

                        // حساب أقصى خصم إضافي مسموح به دون أن يصبح صافي السطر سالباً
                        decimal maxExtraDiscountBySubTotal = target.SubTotalBaseYER;

                        // اختيار أصغر قيمة يمكن لهذا السطر امتصاصها بأمان
                        decimal absorbable = Math.Min(
                            remainingDiscountToDistribute,
                            Math.Min(maxExtraDiscountByConstraint, maxExtraDiscountBySubTotal));

                        // إذا لم يستطع هذا السطر امتصاص أي مبلغ، ننتقل للسطر التالي
                        if (absorbable <= 0m) continue;

                        // تحديث سجل السطر بإضافة الخصم الممتص وتقليص الصافي والربح بنفس المقدار
                        processedItems[idx] = target with
                        {
                            DiscountAmount = target.DiscountAmount + absorbable,
                            SubTotalBaseYER = target.SubTotalBaseYER - absorbable,
                            ProfitAmountYER = target.ProfitAmountYER - absorbable
                        };

                        // زيادة إجمالي خصومات الفاتورة بالمبلغ الممتص
                        totalOrderDiscountYER += absorbable;

                        // إنقاص المتبقي من فارق الجبر المطلوب توزيعه
                        remainingDiscountToDistribute -= absorbable;
                    }
                }
                // حالة الرفع (الفارق موجب): نضيف الفارق إلى أكبر صنف في الفاتورة
                else if (roundingDifferenceYER > 0m)
                {
                    // العثور على فهرس أكبر صنف في الفاتورة من حيث الصافي
                    int largestIdx = processedItems
                        .Select((item, index) => new { item, index })
                        .OrderByDescending(x => x.item.SubTotalBaseYER)
                        .First().index;

                    // جلب الصنف الأكبر لإضافة فارق الجبر الموجب إليه
                    var target = processedItems[largestIdx];

                    // تحديث الصنف بزيادة الصافي والربح بمقدار فارق الجبر
                    processedItems[largestIdx] = target with
                    {
                        SubTotalBaseYER = target.SubTotalBaseYER + roundingDifferenceYER,
                        ProfitAmountYER = target.ProfitAmountYER + roundingDifferenceYER
                    };
                }

                // إعادة حساب إجمالي رأس الفاتورة من مجموع الأسطر لضمان تطابق الرأس مع التفاصيل 100% دائماً
                totalOrderAmountYER = processedItems.Sum(x => x.SubTotalBaseYER);
            }

            // =========================================================================
            // القسم 4: تجميع النتيجة النهائية وإرجاعها (Build Final Result)
            // =========================================================================

            // تغليف كافة المجاميع والأصناف المعالجة في سجل النتيجة النهائي
            var resultData = new OrderCalculationResult(
                TotalAmountYER: totalOrderAmountYER,
                TotalTaxAmountYER: totalOrderTaxYER,
                TotalDiscountAmountYER: totalOrderDiscountYER,
                TotalCostYER: totalOrderCostYER,
                ProcessedItems: processedItems
            );

            // إرجاع نتيجة ناجحة تحتوي على بيانات الفاتورة المحسوبة بالكامل
            return Result<OrderCalculationResult>.Success(resultData);
        }
    }
}