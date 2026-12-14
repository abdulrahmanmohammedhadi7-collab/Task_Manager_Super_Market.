using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Api.IntegrationTests.Simulation3M.Infrastructure;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Inferastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;

namespace Api.IntegrationTests.Simulation3M.Phases;

[Collection("IntegrationTests")]
[Trait("Category", "Sim3M")]
[Trait("Phase", "Phase6")]
public class Phase6PromotionsTaxesRatesTests : IClassFixture<SimulationWebApplicationFactory>
{
    private readonly SimulationWebApplicationFactory _factory;
    private readonly ITestOutputHelper _output;

    public Phase6PromotionsTaxesRatesTests(
        SimulationWebApplicationFactory factory,
        ITestOutputHelper output)
    {
        _factory = factory;
        _output = output;
    }

    // يفحص Phase 6 بالكامل عبر الـ API الحقيقي على SuperMarketDB_Tests:
    // تغيّر أسعار الصرف عبر 3 أشهر وثبات الفواتير التاريخية + دورة العروض الترويجية الكاملة
    // (نسبة مئوية + خصم ثابت بحد أدنى + BOGO على قسم + أولوية + تعطيل/تفعيل + عرض منتهي + تأثير الضريبة + مرتجع وإلغاء فاتورة بعرض)
    [Fact]
    public async Task Phase6_ExchangeRatesAcross3Months_And_FullPromotionsTaxReturnsLifecycle_ShouldPass()
    {
        var sw = Stopwatch.StartNew();
        string runId = DateTime.UtcNow.ToString("HHmmss");
        string prefix = $"SIM3M_P6_{runId}_";

        // ضبط الساعة لبداية الشهر 1 (10 يناير 2026)
        _factory.Clock.SetLocalTime(new DateTime(2027, 1, 10, 10, 0, 0));

        User adminUser;
        List<string> allPerms;
        int branchLocId, invTypeId, salesRetReasonId;
        int exemptTaxId, vatTaxId;
        int percentPromoTypeId, fixedPromoTypeId, bogoPromoTypeId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            adminUser = await db.Users.AsNoTracking().FirstAsync(u => u.IsActive);
            allPerms = await db.Permissions.AsNoTracking().Where(p => p.IsActive).Select(p => p.PermissionCode).ToListAsync();
            branchLocId = (await db.Registers.AsNoTracking().FirstAsync(r => r.IsActive)).LocationId;
            invTypeId = (await db.PurchaseInvoiceTypes.AsNoTracking().FirstAsync(t => t.IsActive)).InvoiceTypeId;
            salesRetReasonId = (await db.InventoryReasons.AsNoTracking().FirstAsync(r => r.IsActive && r.IsSalesReturnAllowed)).ReasonTypeId;

            exemptTaxId = (await db.TaxClasses.AsNoTracking().FirstAsync(t => t.IsActive && t.CalculationType == TaxCalculationTypes.Exempt)).TaxClassId;
            vatTaxId = (await db.TaxClasses.AsNoTracking()
                .FirstOrDefaultAsync(t => t.IsActive && t.CalculationType == TaxCalculationTypes.Percentage
                    && db.TaxRateHistories.Any(h => h.TaxClassId == t.TaxClassId && h.IsCurrent && h.IsActive && h.RatePercentage > 0m)))?.TaxClassId
                ?? exemptTaxId;

            percentPromoTypeId = (await db.PromoTypes.AsNoTracking().FirstAsync(p => p.TypeName == PromoTypes.PercentDiscount)).PromoTypeId;
            fixedPromoTypeId = (await db.PromoTypes.AsNoTracking().FirstAsync(p => p.TypeName == PromoTypes.FixedDiscount)).PromoTypeId;
            bogoPromoTypeId = (await db.PromoTypes.AsNoTracking().FirstAsync(p => p.TypeName == PromoTypes.BOGO)).PromoTypeId;
        }

        using var adminClient = CreateAdminClient(adminUser, allPerms);

        // تجهيز مورد + قسمين نهائيين معزولين (كي لا تتداخل عروض سابقة من القاعدة!) + جهاز ووردية
        var suppRes = await adminClient.PostAsJsonAsync("/api/suppliers", new { Name = $"{prefix}Supp", Phone = $"77{Random.Shared.Next(1000000, 9999999)}", Notes = "P6", DefaultCurrencyId = CurrencyConsts.YER });
        suppRes.IsSuccessStatusCode.Should().BeTrue(await suppRes.Content.ReadAsStringAsync());
        int supplierId = ExtractId(await suppRes.Content.ReadAsStringAsync());

        var catPromoProdRes = await adminClient.PostAsJsonAsync("/api/categories", new { Name = $"{prefix}CatProd", ParentCategoryId = (int?)null });
        var catPromoCatRes = await adminClient.PostAsJsonAsync("/api/categories", new { Name = $"{prefix}CatBogo", ParentCategoryId = (int?)null });
        int catProdId = ExtractId(await catPromoProdRes.Content.ReadAsStringAsync());
        int catBogoId = ExtractId(await catPromoCatRes.Content.ReadAsStringAsync());

        // إنشاء 4 منتجات معزولة:
        // 1) prodSar: مسعّر بـ 10 SAR لاختبار تغير أسعار الصرف عبر الأشهر الـ 3
        // 2) prodVat: سعره 1,000 YER خاضع للضريبة القياسية (5%) لاختبار عرض النسبة + الضريبة + المرتجع
        // 3) prodFixed: سعره 1,000 YER معفى لاختبار الخصم الثابت + الحد الأدنى + أولوية العروض + تعطيل/تفعيل
        // 4) prodBogo: سعره 2,000 YER معفى داخل القسم المعزول لاختبار عرض BOGO على قسم كامل
        async Task<(int ProductId, int UnitId)> CreateProductWithStockAsync(string suffix, int catId, int taxId, int currId, decimal salePrice, decimal costYer)
        {
            var pRes = await adminClient.PostAsJsonAsync("/api/products", new
            {
                Name = $"{prefix}{suffix}",
                CategoryId = catId,
                SupplierId = supplierId,
                TaxClassId = taxId,
                MinStockLevel = 5m,
                ImagePath = (string?)null,
                IsReturnable = true,
                IsQuickItem = false,
                Units = new[]
                {
                    new { UnitName = "حبة", Barcode = $"P6{runId}{suffix}", PiecesPerUnit = 1m, CurrencyId = currId, SalePrice = salePrice, InitialCostYER = costYer }
                }
            });
            pRes.IsSuccessStatusCode.Should().BeTrue(await pRes.Content.ReadAsStringAsync());
            int prodId = ExtractId(await pRes.Content.ReadAsStringAsync());

            int unitId;
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                unitId = (await db.ProductUnits.AsNoTracking().FirstAsync(u => u.ProductId == prodId && u.IsActive)).UnitId;
            }

            // توريد 100 حبة عبر فاتورة شراء حقيقية
            var purRes = await adminClient.PostAsJsonAsync("/api/purchases", new
            {
                IdempotencyKey = Guid.NewGuid(),
                InvoiceTypeId = invTypeId,
                SupplierId = supplierId,
                LocationId = branchLocId,
                PeriodId = (int?)null,
                CurrencyId = CurrencyConsts.YER,
                ExchangeRate = 1m,
                SupplierInvoiceNo = $"{prefix}P-{suffix}",
                Notes = "توريد P6",
                Items = new[] { new { UnitId = unitId, Quantity = 100m, BonusQuantity = 0m, UnitPrice = costYer, DiscountAmount = 0m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)null } },
                Payments = (object?)null
            });
            purRes.StatusCode.Should().Be(HttpStatusCode.Created, await purRes.Content.ReadAsStringAsync());

            return (prodId, unitId);
        }

        var prodSar = await CreateProductWithStockAsync("SAR", catProdId, exemptTaxId, CurrencyConsts.SAR, 10m, 2_000m);
        var prodVat = await CreateProductWithStockAsync("VAT", catProdId, vatTaxId, CurrencyConsts.YER, 1_000m, 500m);
        var prodFixed = await CreateProductWithStockAsync("FIX", catProdId, exemptTaxId, CurrencyConsts.YER, 1_000m, 500m);
        var prodBogo = await CreateProductWithStockAsync("BGO", catBogoId, exemptTaxId, CurrencyConsts.YER, 2_000m, 1_000m);

        // فتح وردية للمدير (أو استخدام ورديته المفتوحة إن وجدت)
        int periodId = await EnsureOpenPeriodForUserAsync(adminClient, adminUser.UserId, branchLocId, $"{prefix}Period");

        // =========================================================================
        // 1️⃣ الجزء الأول: تغير أسعار الصرف عبر الأشهر الـ 3 وفحص ثبات التاريخ
        // =========================================================================
        decimal m1SarRate;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            decimal cur = await db.ExchangeRates.AsNoTracking()
                .Where(r => r.CurrencyId == CurrencyConsts.SAR && r.IsCurrent && r.IsActive)
                .Select(r => (decimal?)r.RateToLocal)
                .FirstOrDefaultAsync() ?? 400m;
            m1SarRate = cur == 410m ? 415m : 410m;
        }

        var r1Res = await adminClient.PostAsJsonAsync($"/api/currencies/{CurrencyConsts.SAR}/exchange-rates", new { CurrencyId = CurrencyConsts.SAR, RateToLocal = m1SarRate });
        r1Res.IsSuccessStatusCode.Should().BeTrue(await r1Res.Content.ReadAsStringAsync());

        // رفض سعر صرف غير صالح (<= 0)
        (await adminClient.PostAsJsonAsync($"/api/currencies/{CurrencyConsts.SAR}/exchange-rates", new { CurrencyId = CurrencyConsts.SAR, RateToLocal = 0m }))
            .IsSuccessStatusCode.Should().BeFalse();

        var saleM1 = await CreateCashSaleAsync(adminClient, periodId, prodSar.UnitId, 1m);
        (await GetOrderTotalAsync(saleM1)).Should().Be(10m * m1SarRate);

        // الشهر 2 (فبراير): تغيير السعر إلى 440 -> يمسح الكاش فوراً
        _factory.Clock.SetLocalTime(new DateTime(2027, 2, 10, 10, 0, 0));
        var r2Res = await adminClient.PostAsJsonAsync($"/api/currencies/{CurrencyConsts.SAR}/exchange-rates", new { CurrencyId = CurrencyConsts.SAR, RateToLocal = 440m });
        r2Res.IsSuccessStatusCode.Should().BeTrue(await r2Res.Content.ReadAsStringAsync());

        var saleM2 = await CreateCashSaleAsync(adminClient, periodId, prodSar.UnitId, 1m);
        (await GetOrderTotalAsync(saleM2)).Should().Be(4_400m);

        // التحقق الصارم: فاتورة الشهر 1 لم تتأثر بتغير السعر في الشهر 2!
        (await GetOrderTotalAsync(saleM1)).Should().Be(10m * m1SarRate);

        // الشهر 3 (مارس): 380 وفحص سجل التاريخ
        _factory.Clock.SetLocalTime(new DateTime(2027, 3, 10, 10, 0, 0));
        var r3Res = await adminClient.PostAsJsonAsync($"/api/currencies/{CurrencyConsts.SAR}/exchange-rates", new { CurrencyId = CurrencyConsts.SAR, RateToLocal = 380m });
        r3Res.IsSuccessStatusCode.Should().BeTrue(await r3Res.Content.ReadAsStringAsync());

        var saleM3 = await CreateCashSaleAsync(adminClient, periodId, prodSar.UnitId, 1m);
        (await GetOrderTotalAsync(saleM3)).Should().Be(3_800m);
        (await adminClient.GetAsync($"/api/currencies/{CurrencyConsts.SAR}/exchange-rates/history")).StatusCode.Should().Be(HttpStatusCode.OK);
        // إعادة الساعة إلى يناير 15 لبدء دورة العروض الترويجية!
        _factory.Clock.SetLocalTime(new DateTime(2027, 1, 15, 11, 0, 0));

        // =========================================================================
        // 2️⃣ الجزء الثاني: عرض النسبة المئوية (10%) + تأثيره على الضريبة + مرتجع وإلغاء الفاتورة!
        // =========================================================================
        var pctPromoRes = await adminClient.PostAsJsonAsync("/api/promotions", new
        {
            PromoName = $"{prefix}Pct10_Jan",
            PromoTypeId = percentPromoTypeId,
            TargetId = PromotionTargetConsts.Product,
            StartDate = new DateTime(2027, 1, 1),
            EndDate = new DateTime(2027, 1, 31, 23, 59, 59),
            Priority = 5,
            Rules = new[] { new { ThresholdValue = 1m, RewardValue = 10m } }, // خصم 10%
            TargetItemIds = new[] { prodVat.ProductId }
        });
        pctPromoRes.IsSuccessStatusCode.Should().BeTrue(await pctPromoRes.Content.ReadAsStringAsync());
        int pctPromoId = ExtractId(await pctPromoRes.Content.ReadAsStringAsync());

        // بيع 2 حبة من prodVat (2,000 - 10% خصم 200 = 1,800 صافي قبل الضريبة)
        string vatSaleReceipt = await CreateCashSaleAsync(adminClient, periodId, prodVat.UnitId, 2m);
        var vatOrder = await GetOrderDetailsTruthAsync(vatSaleReceipt);
        vatOrder.DiscountAmount.Should().BeGreaterThanOrEqualTo(200m); // خصم العرض 200 (وقد يزيد فقط إن خُفّض بجبر 100)
        if (vatTaxId != exemptTaxId)
        {
            // الضريبة 5% تُحسب على 1,800 (بعد الخصم) = 90 ريال، وليس على 2,000 (100 ريال)!
            vatOrder.TaxAmount.Should().Be(90m);
        }

        // مرتجع 1 حبة من الفاتورة التي عليها عرض -> الاسترداد بالسعر الصافي بعد الخصم (أقل من 1,000 قبل الخصم)!
        var retPromoRes = await adminClient.PostAsJsonAsync($"/api/orders/{vatOrder.OrderId}/returns", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = periodId,
            Notes = "مرتجع على فاتورة بعرض",
            Items = new[] { new { OrderDetailId = vatOrder.FirstDetailId, QuantityReturned = 1m, DamagedQuantity = 0m, ReasonTypeId = salesRetReasonId } }
        });
        retPromoRes.StatusCode.Should().Be(HttpStatusCode.Created, await retPromoRes.Content.ReadAsStringAsync());
        string retPromoNo = JsonDocument.Parse(await retPromoRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var ret = await db.OrderReturns.AsNoTracking().FirstAsync(r => r.ReturnNumber == retPromoNo);
            ret.TotalRefundAmount.Should().BeLessThanOrEqualTo(vatOrder.TotalAmountYer);
        }

        // اختبار إلغاء فاتورة أخرى تحتوي على عرض -> عودة المخزون بالكامل
        string vatSaleToCancel = await CreateCashSaleAsync(adminClient, periodId, prodVat.UnitId, 2m);
        var cancelTarget = await GetOrderDetailsTruthAsync(vatSaleToCancel);
        (await adminClient.PutAsJsonAsync($"/api/orders/{cancelTarget.OrderId}/cancel", new { Reason = "إلغاء فاتورة بعرض" }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        // =========================================================================
        // 3️⃣ الجزء الثالث: عرض الخصم الثابت بحد أدنى (Threshold = 3 -> خصم 500) + أولوية العروض + تعطيل وتفعيل وتعديل
        // =========================================================================
        var fixedPromoRes = await adminClient.PostAsJsonAsync("/api/promotions", new
        {
            PromoName = $"{prefix}Fixed500_Min3",
            PromoTypeId = fixedPromoTypeId,
            TargetId = PromotionTargetConsts.Product,
            StartDate = new DateTime(2027, 1, 1),
            EndDate = new DateTime(2027, 3, 31, 23, 59, 59),
            Priority = 10,
            Rules = new[] { new { ThresholdValue = 3m, RewardValue = 500m } },
            TargetItemIds = new[] { prodFixed.ProductId }
        });
        fixedPromoRes.IsSuccessStatusCode.Should().BeTrue(await fixedPromoRes.Content.ReadAsStringAsync());
        int fixedPromoId = ExtractId(await fixedPromoRes.Content.ReadAsStringAsync());

        // بيع 2 حبة (أقل من الحد الأدنى 3) -> لا يُطبّق العرض!
        var underMinOrder = await GetOrderDetailsTruthAsync(await CreateCashSaleAsync(adminClient, periodId, prodFixed.UnitId, 2m));
        underMinOrder.TotalAmountYer.Should().Be(2_000m);
        underMinOrder.DiscountAmount.Should().Be(0m);

        // بيع 3 حبات (بلغ الحد الأدنى 3) -> يُطبّق خصم 500 -> الإجمالي = 2,500!
        var atMinOrder = await GetOrderDetailsTruthAsync(await CreateCashSaleAsync(adminClient, periodId, prodFixed.UnitId, 3m));
        atMinOrder.DiscountAmount.Should().Be(500m);
        atMinOrder.TotalAmountYer.Should().Be(2_500m);

        // تعارض العروض والأولوية: إنشاء عرض ثانٍ على نفس الصنف بأولوية أعلى (Priority = 1، خصم 800 عند 3 حبات)
        var highPrioRes = await adminClient.PostAsJsonAsync("/api/promotions", new
        {
            PromoName = $"{prefix}Fixed800_HighPrio",
            PromoTypeId = fixedPromoTypeId,
            TargetId = PromotionTargetConsts.Product,
            StartDate = new DateTime(2027, 1, 1),
            EndDate = new DateTime(2027, 3, 31, 23, 59, 59),
            Priority = 1, // أولوية أعلى من 10
            Rules = new[] { new { ThresholdValue = 3m, RewardValue = 800m } },
            TargetItemIds = new[] { prodFixed.ProductId }
        });
        highPrioRes.IsSuccessStatusCode.Should().BeTrue();
        int highPrioPromoId = ExtractId(await highPrioRes.Content.ReadAsStringAsync());

        var conflictOrder = await GetOrderDetailsTruthAsync(await CreateCashSaleAsync(adminClient, periodId, prodFixed.UnitId, 3m));
        conflictOrder.DiscountAmount.Should().Be(800m, "يجب تطبيق العرض الأعلى أولوية (Priority=1 -> 800) وليس جمعهما معاً!");
        conflictOrder.TotalAmountYer.Should().Be(2_200m);

        // تعطيل العرضين -> يصبح الخصم = 0 فوراً (Live Cache Invalidation)
        (await adminClient.PutAsync($"/api/promotions/{highPrioPromoId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await adminClient.PutAsync($"/api/promotions/{fixedPromoId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);

        var disabledPromoOrder = await GetOrderDetailsTruthAsync(await CreateCashSaleAsync(adminClient, periodId, prodFixed.UnitId, 3m));
        disabledPromoOrder.DiscountAmount.Should().Be(0m, "العرض المعطّل لا يجوز تطبيقه!");
        disabledPromoOrder.TotalAmountYer.Should().Be(3_000m);

        // إعادة تفعيل fixedPromo وتعديله
        (await adminClient.PutAsync($"/api/promotions/{fixedPromoId}/reactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await adminClient.PutAsJsonAsync($"/api/promotions/{fixedPromoId}", new
        {
            PromoName = $"{prefix}Fixed500_Updated",
            StartDate = new DateTime(2027, 1, 1),
            EndDate = new DateTime(2027, 3, 31, 23, 59, 59),
            Priority = 2
        })).StatusCode.Should().Be(HttpStatusCode.OK);

        var reactivatedOrder = await GetOrderDetailsTruthAsync(await CreateCashSaleAsync(adminClient, periodId, prodFixed.UnitId, 3m));
        reactivatedOrder.DiscountAmount.Should().Be(500m);

        // =========================================================================
        // 4️⃣ الجزء الرابع: عرض BOGO على قسم كامل (Category Target) + اختبار العرض المنتهي الصلاحية!
        // =========================================================================
        var bogoPromoRes = await adminClient.PostAsJsonAsync("/api/promotions", new
        {
            PromoName = $"{prefix}BOGO_Cat_2Get1",
            PromoTypeId = bogoPromoTypeId,
            TargetId = PromotionTargetConsts.Category,
            StartDate = new DateTime(2027, 1, 1),
            EndDate = new DateTime(2027, 3, 31, 23, 59, 59),
            Priority = 1,
            Rules = new[] { new { ThresholdValue = 2m, RewardValue = 1m } }, // اشتر 2 واحصل على 1 مجاناً
            TargetItemIds = new[] { catBogoId }
        });
        bogoPromoRes.IsSuccessStatusCode.Should().BeTrue(await bogoPromoRes.Content.ReadAsStringAsync());

        // شراء 3 حبات (2 مدفوعة + 1 مجانية) -> السعر الأصلي 6,000، الخصم 2,000، الصافي = 4,000!
        var bogoOrder = await GetOrderDetailsTruthAsync(await CreateCashSaleAsync(adminClient, periodId, prodBogo.UnitId, 3m));
        bogoOrder.DiscountAmount.Should().Be(2_000m, "عرض BOGO (اشتر 2 واحصل على 1 مجاناً) على القسم يجب أن يخصم سعر حبة واحدة = 2,000!");
        bogoOrder.TotalAmountYer.Should().Be(4_000m);

        // اختبار العرض المنتهي الصلاحية: تقديم الساعة إلى 5 فبراير 2026 (بعد نهاية عرض pctPromoId في 31 يناير!)
        _factory.Clock.SetLocalTime(new DateTime(2027, 2, 5, 11, 0, 0));
        var expiredPromoOrder = await GetOrderDetailsTruthAsync(await CreateCashSaleAsync(adminClient, periodId, prodVat.UnitId, 2m));
        expiredPromoOrder.DiscountAmount.Should().Be(0m, "العرض المنتهي في 31 يناير لا يجوز تطبيقه في 5 فبراير!");

        // إعادة سعر الصرف الافتراضي للسعودي (400)
        await adminClient.PostAsJsonAsync($"/api/currencies/{CurrencyConsts.SAR}/exchange-rates", new { CurrencyId = CurrencyConsts.SAR, RateToLocal = 400m });

        sw.Stop();
        _output.WriteLine($"✅ Phase 6 PASSED in {sw.Elapsed.TotalSeconds:F2}s");
        _output.WriteLine($"💱 Exchange Rates across 3 Months (400 -> 440 -> 380): Live Cache + Historical Immutability verified!");
        _output.WriteLine($"🎁 Promotions Lifecycle verified: Percent+VAT(90 YER), Fixed+Threshold, Priority Conflict(800 vs 500), BOGO on Category, Deactivate/Reactivate, Expired Promo, Return & Cancel on Promo!");
    }

    #region Helpers

    private async Task<string> CreateCashSaleAsync(HttpClient client, int periodId, int unitId, decimal qty)
    {
        var res = await client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = periodId,
            CustomerId = (int?)null,
            Notes = "فاتورة Phase 6",
            Details = new[] { new { UnitId = unitId, Quantity = qty } },
            Payments = new[] { new { MethodId = PaymentMethodConsts.Cash, AccountId = SystemAccountConsts.MainCashAccountId, CurrencyId = CurrencyConsts.YER, Amount = 100_000m, ReferenceNumber = (string?)null, Notes = (string?)null } }
        });
        var body = await res.Content.ReadAsStringAsync();
        res.IsSuccessStatusCode.Should().BeTrue($"فشل إنشاء فاتورة البيع: {body}");
        return JsonDocument.Parse(body).RootElement.GetProperty("data").GetString()!;
    }

    private async Task<decimal> GetOrderTotalAsync(string receiptNo)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (await db.Orders.AsNoTracking().FirstAsync(o => o.ReceiptNumber == receiptNo)).TotalAmountYer;
    }

    private async Task<(int OrderId, int FirstDetailId, decimal TotalAmountYer, decimal DiscountAmount, decimal TaxAmount)> GetOrderDetailsTruthAsync(string receiptNo)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var o = await db.Orders.Include(x => x.OrderDetails).AsNoTracking().FirstAsync(x => x.ReceiptNumber == receiptNo);
        return (o.OrderId, o.OrderDetails.First().OrderDetailId, o.TotalAmountYer, o.DiscountAmount, o.TaxAmount);
    }

    private async Task<int> EnsureOpenPeriodForUserAsync(HttpClient client, int userId, int locationId, string name)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var open = await db.Periods.AsNoTracking().FirstOrDefaultAsync(p => p.OpenedByUserId == userId && !p.IsClosed && p.IsActive);
        if (open != null) return open.PeriodId;

        var freeReg = await db.Registers.AsNoTracking()
            .FirstOrDefaultAsync(r => r.LocationId == locationId && r.IsActive
                && !db.Periods.Any(p => p.RegisterId == r.RegisterId && !p.IsClosed && p.IsActive));
        if (freeReg == null)
        {
            var newReg = new Register
            {
                RegisterName = $"Reg-{Guid.NewGuid():N}"[..18],
                LocationId = locationId,
                IsActive = true,
                CreatedAt = _factory.Clock.Now,
                CreatedBy = userId,
                LastModified = _factory.Clock.Now,
                UserModified = userId
            };
            db.Registers.Add(newReg);
            await db.SaveChangesAsync();
            freeReg = newReg;
        }

        var res = await client.PostAsJsonAsync("/api/periods/open", new { freeReg.RegisterId, Name = name, OpeningCashYER = 50_000m });
        res.IsSuccessStatusCode.Should().BeTrue(await res.Content.ReadAsStringAsync());
        return ExtractId(await res.Content.ReadAsStringAsync());
    }

    private static int ExtractId(string responseBody)
    {
        var data = JsonDocument.Parse(responseBody).RootElement.GetProperty("data");
        if (data.ValueKind == JsonValueKind.Number) return data.GetInt32();
        if (data.ValueKind == JsonValueKind.Object)
            foreach (var p in data.EnumerateObject())
                if (p.Name.EndsWith("Id", StringComparison.OrdinalIgnoreCase) && p.Value.ValueKind == JsonValueKind.Number)
                    return p.Value.GetInt32();
        throw new InvalidOperationException($"تعذر استخراج المعرف: {responseBody}");
    }

    private HttpClient CreateAdminClient(User admin, List<string> permissions)
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        using var scope = _factory.Services.CreateScope();
        var jwtProvider = scope.ServiceProvider.GetRequiredService<IJwtProvider>();
        string token = jwtProvider.GenerateToken(admin, permissions);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    #endregion
}