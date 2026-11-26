
using Application.DTOs.PurchaseInvoices;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;


// Summary:
// تقوم هذه الخدمة بمعالجة الآثار المترتبة على فاتورة المشتريات بعد احتساب تفاصيلها، وتشمل:
// 1. التحقق من صحة المدخلات الأساسية قبل بدء التنفيذ.
// 2. إضافة تفاصيل فاتورة المشتريات وربطها بالفاتورة الرئيسية.
// 3. تحديث أرصدة المخزون في موقع الاستلام أو إنشاء أرصدة جديدة عند الحاجة.
// 4. تسجيل جميع حركات دخول المخزون في جدول InventoryLogs مع توثيق الرصيد بعد كل حركة.
// 5. حساب التكلفة الجديدة للمنتجات باستخدام طريقة المتوسط المرجّح (Weighted Average Cost) وفق معيار IAS 2.
// 6. تحديث سجل تاريخ الأسعار ProductPriceHistory عند تغير تكلفة المنتج، مع إغلاق سجل التكلفة السابق.
// 7. المحافظة على سعر البيع الحالي دون تغييره عند تحديث تكلفة المنتج.
// تعتمد الخدمة على الكميات والتكاليف بالعملة الأساسية YER، وتستخدم بيانات الوحدات الأساسية لحساب تكلفة الحبة الواحدة بدقة.

namespace Application.Services; 

public class PurchaseInventoryService : IPurchaseInventoryService 
{
    private readonly IGenericRepository<InventoryBalance> _inventoryBalanceRepo; 
    private readonly IGenericRepository<InventoryLog> _inventoryLogRepo;
    private readonly IGenericRepository<ProductUnit> _unitRepo; 
    private readonly IGenericRepository<ProductPriceHistory> _priceHistoryRepo; 

    public PurchaseInventoryService(
        IGenericRepository<InventoryBalance> inventoryBalanceRepo, 
        IGenericRepository<InventoryLog> inventoryLogRepo,
        IGenericRepository<ProductUnit> unitRepo, 
        IGenericRepository<ProductPriceHistory> priceHistoryRepo) 
    {
        _inventoryBalanceRepo = inventoryBalanceRepo; 
        _inventoryLogRepo = inventoryLogRepo; 
        _unitRepo = unitRepo;
        _priceHistoryRepo = priceHistoryRepo; 
    }

    // تنفيذ تحديث المخزون وحساب التكلفة بعد استلام فاتورة المشتريات.
    public async Task ApplyInventoryAndCostingAsync(
        PurchaseInvoice invoice, // فاتورة المشتريات التي سيتم ربط تفاصيل وحركات المخزون بها.
        IReadOnlyList<ProcessedPurchaseItem> processedItems, // عناصر الفاتورة بعد معالجة الكميات والأسعار والضرائب.
        int locationId, // رقم المخزن أو الموقع الذي سيتم استلام البضاعة فيه.
        int userId, // رقم المستخدم الذي ينفذ العملية.
        DateTime now) // الوقت المستخدم لتسجيل تواريخ العملية.
    {

        // استخراج أرقام المنتجات دون تكرار لتقليل الاستعلامات.
        var distinctProductIds = processedItems.Select(i => i.ProductId).Distinct().ToList();

        // 1. جلب إجمالي المخزون القديم لكل منتج عبر جميع المواقع الفعالة لحساب المتوسط المرجّح.
        var allActiveBalances = await _inventoryBalanceRepo.GetAllAsync(
            selector: b => new { b.ProductId, b.Quantity }, 
            predicate: b => distinctProductIds.Contains(b.ProductId) && b.Location.IsActive); 

        var oldTotalStockPerProduct = allActiveBalances // البدء بأرصدة المخزون القديمة.
            .GroupBy(b => b.ProductId) // تجميع الأرصدة حسب رقم المنتج.
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity)); // إنشاء Dictionary يحتوي على إجمالي كمية كل منتج عبر المواقع.

        // 2. جلب أرصدة المنتجات الموجودة في موقع الاستلام فقط مع تفعيل التتبع لتحديثها.
        var locationBalancesList = await _inventoryBalanceRepo.GetListTrackedAsync(
            b => b.LocationId == locationId && distinctProductIds.Contains(b.ProductId)); // جلب أرصدة المنتجات في موقع الاستلام مع تتبع EF Core للتعديلات.

        var locationBalancesDict = locationBalancesList.ToDictionary(b => b.ProductId); // تحويل الأرصدة إلى Dictionary للوصول إلى رصيد المنتج باستخدام ProductId.

        // 3. إنشاء تفاصيل الفاتورة وتوريد المخزون وتوثيق حركات الدخول.
        foreach (var item in processedItems) // المرور على جميع عناصر الفاتورة المعالجة.
        {
            invoice.PurchaseInvoiceDetails.Add(new PurchaseInvoiceDetail // إنشاء سجل تفاصيل جديد وربطه بفاتورة المشتريات.
            {
                UnitId = item.UnitId, // حفظ رقم الوحدة التي تم الشراء بها.
                PiecesPerUnitSnapshot = item.PiecesPerUnitSnapshot, // حفظ عدد الحبات داخل الوحدة وقت الشراء.
                Quantity = item.Quantity, // حفظ الكمية المشتراة.
                BonusQuantity = item.BonusQuantity, // حفظ كمية البونص المجانية.
                UnitPrice = item.UnitPrice, // حفظ سعر شراء الوحدة.
                DiscountAmount = item.DiscountAmount, // حفظ الخصم على السطر.
                ExpiryDate = item.ExpiryDate, // حفظ تاريخ انتهاء الصلاحية إن وجد.
                TaxPercentage = item.TaxPercentage, // حفظ نسبة الضريبة.
                TaxAmountOriginal = item.TaxAmountOriginal, // حفظ قيمة الضريبة بعملة الفاتورة الأصلية.
                SubTotalOriginal = item.SubTotalOriginal, // حفظ إجمالي السطر بعملة الفاتورة الأصلية.
                TaxAmountYer = item.TaxAmountYER, // حفظ الضريبة بعد تحويلها إلى الريال اليمني.
                SubTotalBaseYer = item.SubTotalBaseYER, // حفظ إجمالي السطر بالعملة الأساسية اليمنية.
                EffectiveUnitCostYer = item.EffectiveUnitCostYER, // حفظ التكلفة الفعلية للوحدة بالريال اليمني.
                IsActive = true, // تحديد أن تفاصيل الفاتورة مفعّلة.
                CreatedAt = now, // تسجيل وقت إنشاء التفاصيل.
                CreatedBy = userId, // تسجيل المستخدم الذي أنشأ التفاصيل.
                LastModified = now, // تسجيل وقت آخر تعديل.
                UserModified = userId // تسجيل المستخدم الذي أجرى آخر تعديل.
            });

            // زيادة رصيد المنتج في موقع الاستلام، أو إنشاء رصيد جديد إذا لم يكن موجودًا.
            if (locationBalancesDict.TryGetValue(item.ProductId, out var locBalance)) // البحث عن رصيد المنتج في موقع الاستلام.
            {
                locBalance.Quantity = Math.Round(locBalance.Quantity + item.TotalBasePieces, 3); // إضافة الكمية المستلمة إلى الرصيد الحالي وتقريبها إلى 3 منازل عشرية.
                locBalance.LastModified = now; // تحديث وقت آخر تعديل على الرصيد.
                locBalance.UserModified = userId; // تسجيل المستخدم الذي عدّل الرصيد.
            }
            else // إذا لم يكن للمنتج رصيد مسجل في موقع الاستلام.
            {
                locBalance = new InventoryBalance // إنشاء سجل رصيد مخزون جديد.
                {
                    LocationId = locationId, // تحديد موقع استلام البضاعة.
                    ProductId = item.ProductId, // تحديد المنتج الذي سيتم إنشاء الرصيد له.
                    Quantity = item.TotalBasePieces, // تسجيل الكمية المستلمة كرصيد ابتدائي.
                    CreatedAt = now, // تسجيل وقت إنشاء الرصيد.
                    CreatedBy = userId, // تسجيل المستخدم الذي أنشأ الرصيد.
                    LastModified = now, // تسجيل وقت آخر تعديل.
                    UserModified = userId // تسجيل المستخدم الذي أجرى آخر تعديل.
                };
                await _inventoryBalanceRepo.AddAsync(locBalance); // إضافة سجل الرصيد الجديد إلى قاعدة البيانات.
                locationBalancesDict[item.ProductId] = locBalance; // إضافة الرصيد الجديد إلى Dictionary للوصول إليه لاحقًا.
            }

            // توثيق حركة دخول البضاعة في سجل المخزون باستخدام سبب الشراء (PURCHASE = 4).
            await _inventoryLogRepo.AddAsync(new InventoryLog // إنشاء سجل جديد لحركة دخول المخزون.
            {
                UnitId = item.UnitId, // تسجيل الوحدة التي تم الشراء بها.
                PurchaseInvoice = invoice, // ربط حركة المخزون بفاتورة المشتريات الحالية.
                LocationId = locationId, // تحديد الموقع الذي استقبل البضاعة.
                ChangeQuantity = item.TotalBasePieces, // تسجيل مقدار الزيادة في المخزون بالحبات الأساسية.
                BalanceAfterChange = locBalance.Quantity, // تسجيل رصيد المنتج بعد إضافة الكمية المستلمة.
                ReasonTypeId = InventoryReasonConsts.Purchase, // تحديد أن سبب حركة المخزون هو الشراء.
                LogDate = now, // تسجيل وقت حدوث حركة المخزون.
                IsActive = true, // تحديد أن سجل الحركة مفعّل.
                CreatedAt = now, // تسجيل وقت إنشاء سجل الحركة.
                CreatedBy = userId, // تسجيل المستخدم الذي أنشأ سجل الحركة.
                LastModified = now, // تسجيل وقت آخر تعديل.
                UserModified = userId // تسجيل المستخدم الذي أجرى آخر تعديل.
            });
        }

        // 4. جلب الوحدات الأساسية للمنتجات لحساب التكلفة الجديدة بالمتوسط المرجّح.
        var baseUnits = await _unitRepo.GetAllAsync(
            selector: u => new { u.UnitId, u.ProductId, u.SalePrice }, // جلب رقم الوحدة ورقم المنتج وسعر البيع فقط.
            predicate: u => distinctProductIds.Contains(u.ProductId) && u.PiecesPerUnit == 1m && u.IsActive); // جلب الوحدات الأساسية المفعّلة التي تمثل كل واحدة منها حبة واحدة.

        var baseUnitIds = baseUnits.Select(u => u.UnitId).ToList(); // استخراج أرقام الوحدات الأساسية لاستخدامها في جلب سجلات التكلفة.

        var currentHistories = await _priceHistoryRepo.GetListTrackedAsync(
            ph => baseUnitIds.Contains(ph.UnitId) && ph.IsCurrent && ph.IsActive == true); // جلب سجلات التكلفة الحالية والمفعّلة مع تتبعها للتعديل.

        var historyByUnitDict = currentHistories.ToDictionary(ph => ph.UnitId); // تحويل سجلات التكلفة إلى Dictionary باستخدام رقم الوحدة.

        // تجميع الكميات والتكاليف المضافة لكل منتج لمعالجة تكرار المنتج في أكثر من سطر بالفاتورة.
        foreach (var prodGroup in processedItems.GroupBy(i => i.ProductId)) // تجميع عناصر الفاتورة حسب المنتج.
        {
            int productId = prodGroup.Key; // استخراج رقم المنتج الحالي.
            var baseUnit = baseUnits.FirstOrDefault(u => u.ProductId == productId); // البحث عن الوحدة الأساسية التابعة للمنتج.
            if (baseUnit == null) continue; // تجاوز المنتج إذا لم توجد له وحدة أساسية.

            decimal addedPieces = prodGroup.Sum(x => x.TotalBasePieces); // حساب إجمالي الحبات المضافة لهذا المنتج.
            decimal addedCostYER = prodGroup.Sum(x => x.SubTotalBaseYER); // حساب إجمالي تكلفة الكميات المضافة بالريال اليمني.
            if (addedPieces <= 0m) continue; // تجاوز الحساب إذا لم توجد كمية موجبة مضافة.

            oldTotalStockPerProduct.TryGetValue(productId, out decimal oldQty); // جلب إجمالي المخزون القديم للمنتج، أو صفر إذا لم يوجد.
            historyByUnitDict.TryGetValue(baseUnit.UnitId, out var currentHist); // جلب سجل التكلفة الحالي للوحدة الأساسية، أو null إذا لم يوجد.
            decimal oldCost = currentHist?.EffectiveCost ?? 0m; // قراءة التكلفة القديمة، أو استخدام صفر إذا لم يوجد سجل.

            // حساب المتوسط المرجّح: (قيمة المخزون القديم + تكلفة الشحنة الجديدة) ÷ إجمالي الكمية بعد الشراء.
            decimal newBaseCost = (oldQty > 0m && oldCost > 0m) // التحقق من وجود كمية وتكلفة قديمتين صالحتين للحساب.
                ? Math.Round(((oldQty * oldCost) + addedCostYER) / (oldQty + addedPieces), 4) // حساب متوسط تكلفة المخزون القديم والجديد وتقريب النتيجة إلى 4 منازل عشرية.
                : Math.Round(addedCostYER / addedPieces, 4); // إذا لم يوجد مخزون قديم بتكلفة صالحة، نحسب تكلفة الحبة من الشحنة الجديدة فقط.

            // إنشاء سجل تاريخي جديد فقط إذا لم يوجد سجل حالي أو تغيرت التكلفة.
            if (currentHist == null || currentHist.EffectiveCost != newBaseCost) // مقارنة التكلفة الجديدة بالتكلفة المسجلة حاليًا.
            {
                // المحافظة على سعر البيع الحالي دون تغييره عند تحديث تكلفة المنتج.
                decimal preservedSalePrice = currentHist?.EffectivePrice ?? baseUnit.SalePrice; // استخدام سعر البيع من السجل الحالي، أو سعر الوحدة إذا لم يوجد سجل.

                if (currentHist != null) // إذا كان هناك سجل تكلفة حالي سابق.
                {
                    DateTime closeTime = now < currentHist.ChangeDate ? currentHist.ChangeDate : now; // تحديد وقت إغلاق السجل السابق دون أن يسبق تاريخ بدايته.
                    currentHist.IsCurrent = false; // جعل السجل السابق غير حالي.
                    currentHist.EndDate = closeTime; // تحديد تاريخ انتهاء السجل السابق.
                    currentHist.LastModified = now; // تحديث وقت آخر تعديل للسجل السابق.
                    currentHist.UserModified = userId; // تسجيل المستخدم الذي عدّل السجل السابق.
                }

                await _priceHistoryRepo.AddAsync(new ProductPriceHistory // إنشاء سجل تاريخي جديد لتكلفة المنتج.
                {
                    UnitId = baseUnit.UnitId, // ربط سجل التكلفة بالوحدة الأساسية.
                    EffectivePrice = preservedSalePrice, // حفظ سعر البيع الحالي دون تغييره.
                    EffectiveCost = newBaseCost, // حفظ التكلفة الجديدة الناتجة عن المتوسط المرجّح.
                    ChangeDate = now, // تسجيل وقت بدء تطبيق التكلفة الجديدة.
                    EndDate = null, // ترك تاريخ النهاية فارغًا لأن السجل الحالي لم ينتهِ بعد.
                    IsCurrent = true, // تحديد أن هذا هو سجل التكلفة الحالي.
                    IsActive = true, // تحديد أن السجل مفعّل.
                    CreatedAt = now, // تسجيل وقت إنشاء السجل.
                    CreatedBy = userId, // تسجيل المستخدم الذي أنشأ السجل.
                    LastModified = now, // تسجيل وقت آخر تعديل.
                    UserModified = userId // تسجيل المستخدم الذي أجرى آخر تعديل.
                });
            }
        }
    }
}
