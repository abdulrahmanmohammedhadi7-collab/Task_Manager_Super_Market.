using Application.Common.Models;
using Application.DTOs.PurchaseInvoices;
using Application.Features.PurchaseInvoices.Commands.CreatePurchaseInvoice;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;

// <summary>
// خدمة مسؤولة عن حساب إجماليات فواتير المشتريات، بما في ذلك الخصومات والضرائب
// وتحويل المبالغ إلى العملة الأساسية (الريال اليمني)، وحساب التكلفة الفعلية للوحدات
// بعد احتساب الكميات المجانية (Bonus)، مع التحقق من صلاحية المنتجات والوحدات
// وحساب مجموع الدفعات الفورية وتحديد حالة سداد الفاتورة (مدفوعة، جزئية، أو آجلة).
// </summary>


namespace Application.Services
{
    public class PurchasePricingService : IPurchasePricingService
    {
        private readonly IGenericRepository<ProductUnit> _unitRepo;
        public PurchasePricingService(IGenericRepository<ProductUnit> unitRepo)
        {
            _unitRepo = unitRepo;
        }

        public async Task<Result<PurchaseCalculationResult>> CalculateTotalsAsync(IReadOnlyList<CreatePurchaseInvoiceItemDto> items,IReadOnlyList<CreatePurchasePaymentItemDto>? payments,decimal exchangeRate)
        {
            // 1.استخراج أرقام الوحدات المطلوبة من عناصر الفاتورة.
            // Distinct تمنع تكرار رقم الوحدة إذا تكررت في أكثر من سطر.
            var requestedUnitIds = items.Select(i => i.UnitId).Distinct().ToList();

            var unitsData = await _unitRepo.GetAllAsync(
                selector: u => new
                { 
                    u.UnitId,                                 // رقم الوحدة.
                    u.UnitName,                              // اسم الوحدة مثل كرتون أو حبة.
                    u.IsActive,                             // هل الوحدة مفعّلة؟
                    u.PiecesPerUnit ,                      // عدد الحبات الموجودة داخل الوحدة الواحدة.
                    u.ProductId,                          // رقم المنتج الذي تتبعه هذه الوحدة.
                    ProductName = u.Product.Name,        // جلب اسم المنتج الأب المرتبط بالوحدة.
                    IsProductActive = u.Product.IsActive// جلب حالة تفعيل المنتج الأب.
                },

                // جلب الوحدات التي أرقامها موجودة ضمن القائمة المطلوبة فقط.
                predicate: u => requestedUnitIds.Contains(u.UnitId));

            // التأكد من أن جميع الوحدات المطلوبة موجودة في قاعدة البيانات.
            // إذا كان عدد الوحدات التي تم جلبها أقل من عدد الوحدات المطلوبة، فهذا يعني أن بعضها غير موجود.
            if (unitsData.Count != requestedUnitIds.Count)

                // إيقاف العملية وإرجاع رسالة تفيد بأن إحدى الوحدات غير موجودة.
                return Result<PurchaseCalculationResult>.Failure("إحدى وحدات الأصناف المحددة غير موجودة.", 404);

            // تحويل قائمة الوحدات إلى Dictionary لتسهيل الوصول إلى بيانات الوحدة باستخدام UnitId.
            var unitsDict = unitsData.ToDictionary(u => u.UnitId);

            // 2. فحص فعالية الوحدات وحساب السطور والإجماليات بالعملة الأصلية وباليمني

            // إنشاء قائمة لتخزين عناصر الفاتورة بعد الانتهاء من حساباتها.
            var processedItems = new List<ProcessedPurchaseItem>(items.Count);

            // متغير لتجميع إجمالي الخصومات بعملة الفاتورة الأصلية.
            decimal totalDiscountOrig = 0m;

            // متغير لتجميع إجمالي الضرائب بعملة الفاتورة الأصلية.
            decimal totalTaxOrig = 0m;

            // متغير لتجميع إجمالي الفاتورة بعملتها الأصلية.
            decimal totalAmountOrig = 0m;

            // المرور على كل عنصر من عناصر فاتورة المشتريات.
            foreach (var req in items)
            {
                // الحصول على بيانات الوحدة الحالية من Dictionary باستخدام UnitId.
                var unit = unitsDict[req.UnitId];

                // التأكد من أن الوحدة والمنتج الأب كلاهما مفعّلان.
                if (!unit.IsActive || !unit.IsProductActive)

                    // إذا كانت الوحدة أو المنتج معطّلين، نوقف العملية ونعيد رسالة توضح السبب.
                    return Result<PurchaseCalculationResult>.Failure(
                        $"الصنف ({unit.ProductName} - {unit.UnitName}) معطّل حالياً ولا يمكن شراؤه.", 400);

                // حساب صافي السطر والضريبة بعملة الفاتورة الأصلية.

                // حساب إجمالي السطر قبل الخصم والضريبة: الكمية × سعر الوحدة.
                decimal lineGrossOrig = req.Quantity * req.UnitPrice;

                // طرح الخصم من إجمالي السطر.
                // Math.Max تضمن ألا تصبح النتيجة أقل من صفر.
                decimal lineNetBeforeTaxOrig = Math.Max(0m, lineGrossOrig - req.DiscountAmount);

                // حساب الضريبة على المبلغ بعد الخصم.
                // TaxPercentage / 100 لتحويل النسبة المئوية إلى نسبة عشرية.
                // ثم تقريب الناتج حسب دالة MoneyCalculator.
                decimal lineTaxOrig = MoneyCalculator.RoundDecimal(lineNetBeforeTaxOrig * (req.TaxPercentage / 100m));

                // حساب إجمالي السطر بعد إضافة الضريبة إلى المبلغ بعد الخصم.
                decimal lineSubTotalOrig = MoneyCalculator.RoundDecimal(lineNetBeforeTaxOrig + lineTaxOrig);

                // تحويل الضريبة إلى العملة الأساسية اليمنية بضربها في سعر الصرف.
                decimal lineTaxYER = MoneyCalculator.RoundDecimal(lineTaxOrig * exchangeRate);

                // تحويل إجمالي السطر إلى العملة الأساسية اليمنية.
                decimal lineSubTotalYER = MoneyCalculator.RoundDecimal(lineSubTotalOrig * exchangeRate);

                // حساب التكلفة الفعلية للوحدة بعد احتساب البونص والخصم والضريبة (IAS 2).

                // حساب إجمالي الكمية المستلمة، وتشمل الكمية المشتراة وكمية البونص المجانية.
                decimal totalReceivedUnits = req.Quantity + req.BonusQuantity;

                // حساب تكلفة الوحدة الفعلية بالريال اليمني.
                // نقسم إجمالي تكلفة السطر باليمني على إجمالي الوحدات المستلمة.
                // إذا كانت الكمية المستلمة أكبر من صفر نحسب التكلفة، وإلا تكون صفرًا.
                decimal effectiveUnitCostYER = totalReceivedUnits > 0m
                    ? Math.Round(lineSubTotalYER / totalReceivedUnits, 4)
                    : 0m;

                // تحويل إجمالي الوحدات المستلمة إلى عدد الحبات الأساسية.
                // نضرب عدد الوحدات في عدد الحبات داخل كل وحدة.
                // ثم نقرب الناتج إلى 3 منازل عشرية.
                decimal totalBasePieces = Math.Round(totalReceivedUnits * unit.PiecesPerUnit, 3);

                // إنشاء عنصر معالج يحتوي على بيانات السطر ونتائج الحسابات.
                processedItems.Add(new ProcessedPurchaseItem(
                    // حفظ رقم الوحدة المستخدمة في الفاتورة.
                    UnitId: req.UnitId,

                    // حفظ رقم المنتج الأب المرتبط بالوحدة.
                    ProductId: unit.ProductId,

                    // حفظ اسم المنتج.
                    ProductName: unit.ProductName,

                    // حفظ عدد الحبات داخل الوحدة وقت إنشاء الفاتورة.
                    // Snapshot للاحتفاظ بالقيمة حتى لو تغيرت إعدادات الوحدة لاحقًا.
                    PiecesPerUnitSnapshot: unit.PiecesPerUnit,

                    // حفظ الكمية المشتراة.
                    Quantity: req.Quantity,

                    // حفظ كمية البونص المجانية.
                    BonusQuantity: req.BonusQuantity,

                    // حفظ إجمالي الكمية بالحبات الأساسية.
                    TotalBasePieces: totalBasePieces,

                    // حفظ سعر الوحدة بعملة الفاتورة الأصلية.
                    UnitPrice: req.UnitPrice,

                    // حفظ الخصم على السطر.
                    DiscountAmount: req.DiscountAmount,

                    // حفظ نسبة الضريبة.
                    TaxPercentage: req.TaxPercentage,

                    // حفظ تاريخ انتهاء الصلاحية إن وجد.
                    ExpiryDate: req.ExpiryDate,

                    // حفظ قيمة الضريبة بعملة الفاتورة الأصلية.
                    TaxAmountOriginal: lineTaxOrig,

                    // حفظ إجمالي السطر بعملة الفاتورة الأصلية بعد الخصم والضريبة.
                    SubTotalOriginal: lineSubTotalOrig,

                    // حفظ قيمة الضريبة بعد تحويلها إلى الريال اليمني.
                    TaxAmountYER: lineTaxYER,

                    // حفظ إجمالي السطر بعد تحويله إلى العملة الأساسية اليمنية.
                    SubTotalBaseYER: lineSubTotalYER,

                    // حفظ التكلفة الفعلية للوحدة الواحدة بالريال اليمني.
                    EffectiveUnitCostYER: effectiveUnitCostYER
                ));

                // إضافة خصم السطر الحالي إلى إجمالي خصومات الفاتورة.
                totalDiscountOrig = MoneyCalculator.RoundDecimal(totalDiscountOrig + req.DiscountAmount);

                // إضافة ضريبة السطر الحالي إلى إجمالي ضرائب الفاتورة.
                totalTaxOrig = MoneyCalculator.RoundDecimal(totalTaxOrig + lineTaxOrig);

                // إضافة إجمالي السطر الحالي إلى إجمالي الفاتورة.
                totalAmountOrig = MoneyCalculator.RoundDecimal(totalAmountOrig + lineSubTotalOrig);
            }

            // 3. فحص سقف الدفعات الفورية وتحديد حالة دفع الفاتورة

            // حساب مجموع الدفعات التي سيدفعها المستخدم الآن.
            // إذا لم توجد دفعات، تكون القيمة صفرًا.
            decimal totalPaidNowOrig = payments != null
                ? MoneyCalculator.RoundDecimal(payments.Sum(p => p.Amount))
                : 0m;

            // التأكد من أن مجموع الدفعات لا يتجاوز إجمالي الفاتورة.
            if (totalPaidNowOrig > totalAmountOrig)

                // إذا كانت الدفعات أكبر من إجمالي الفاتورة، نوقف العملية ونعيد رسالة توضح المبالغ.
                return Result<PurchaseCalculationResult>.Failure(
                    $"مجموع الدفعات الفورية ({totalPaidNowOrig}) يتجاوز إجمالي الفاتورة ({totalAmountOrig}).", 400);

            // تحديد حالة دفع الفاتورة بناءً على إجمالي الفاتورة ومجموع الدفعات:
            // Paid = مدفوعة بالكامل.
            // Credit = لم يتم دفع أي مبلغ.
            // Partial = تم دفع جزء من المبلغ فقط.
            int paymentStatusId = totalAmountOrig == 0m || totalPaidNowOrig == totalAmountOrig
                ? PaymentStatusConsts.Paid
                : (totalPaidNowOrig == 0m ? PaymentStatusConsts.Credit : PaymentStatusConsts.Partial);

            // إنشاء كائن يحتوي على النتائج النهائية لجميع الحسابات.
            var result = new PurchaseCalculationResult(
                // إجمالي الخصومات بعملة الفاتورة الأصلية.
                TotalDiscountOriginal: totalDiscountOrig,

                // إجمالي الضرائب بعملة الفاتورة الأصلية.
                TotalTaxOriginal: totalTaxOrig,

                // إجمالي الفاتورة بعملتها الأصلية.
                TotalAmountOriginal: totalAmountOrig,

                // رقم حالة الدفع التي تم تحديدها.
                PaymentStatusId: paymentStatusId,

                // قائمة عناصر الفاتورة بعد إتمام حساباتها.
                ProcessedItems: processedItems
            );

            // إرجاع النتيجة بنجاح مع جميع الحسابات.
            return Result<PurchaseCalculationResult>.Success(result);
        }
    }
}