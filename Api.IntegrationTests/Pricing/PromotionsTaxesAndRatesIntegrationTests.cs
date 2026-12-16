using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.IntegrationTests.Infrastructure;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Api.IntegrationTests.Pricing;

public class PromotionsTaxesAndRatesIntegrationTests : IntegrationTestBase
{
    public PromotionsTaxesAndRatesIntegrationTests(CustomWebApplicationFactory factory) : base(factory) { }

    // 1. تكامل العروض مع الكاش والمبيعات: إنشاء عرض 20% -> مسح الكاش -> فاتورة بيع تطبق الخصم فعلياً في SQL -> تعطيل العرض -> فاتورة جديدة بدون خصم!
    [Fact]
    public async Task Promotion_CreateApplyInLiveOrder_ThenDeactivate_ShouldInvalidateCacheAndRemoveDiscount()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);
            var category = await db.Categories.FirstAsync(c => c.IsActive);
            var percentPromoType = await db.PromoTypes.FirstOrDefaultAsync(t => t.TypeName == PromoTypes.PercentDiscount && t.IsActive);
            if (percentPromoType == null)
            {
                percentPromoType = new PromoType
                {
                    TypeName = PromoTypes.PercentDiscount,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = user.UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = user.UserId
                };
                db.PromoTypes.Add(percentPromoType);
                await db.SaveChangesAsync();
            }
            // نختار فئة ضريبية 0% (إن وجدت) لتكون الأرقام دقيقة بدون فارق جبر
            var taxClass = await db.TaxClasses.FirstOrDefaultAsync(t => t.IsActive && t.DefaultRate == 0m && db.TaxRateHistories.Any(h => h.TaxClassId == t.TaxClassId && h.IsCurrent && h.IsActive))
                           ?? await db.TaxClasses.FirstAsync(t => t.IsActive && db.TaxRateHistories.Any(h => h.TaxClassId == t.TaxClassId && h.IsCurrent && h.IsActive));

            var product = new Product
            {
                Name = $"منتج عرض {Guid.NewGuid():N}"[..25],
                CategoryId = category.CategoryId,
                TaxClassId = taxClass.TaxClassId,
                MinStockLevel = 5m,
                IsReturnable = true,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.Products.Add(product);
            await db.SaveChangesAsync();

            var unit = new ProductUnit
            {
                ProductId = product.ProductId,
                UnitName = "حبة",
                Barcode = $"PRM-{Guid.NewGuid():N}"[..16],
                PiecesPerUnit = 1m,
                CurrencyId = CurrencyConsts.YER,
                SalePrice = 1_000m,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.ProductUnits.Add(unit);
            await db.SaveChangesAsync();

            db.ProductPriceHistories.Add(new ProductPriceHistory
            {
                UnitId = unit.UnitId,
                EffectivePrice = 1_000m,
                EffectiveCost = 500m,
                ChangeDate = DateTime.UtcNow.AddDays(-1),
                IsCurrent = true,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            });

            db.InventoryBalances.Add(new InventoryBalance
            {
                LocationId = register.LocationId,
                ProductId = product.ProductId,
                Quantity = 50m,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            });

            var period = new Period
            {
                RegisterId = register.RegisterId,
                Name = "وردية العروض",
                StartDate = DateTime.UtcNow.AddHours(-1),
                OpenedByUserId = user.UserId,
                OpeningCashYer = 10_000m,
                IsClosed = false,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.Periods.Add(period);
            await db.SaveChangesAsync();

            return new { user.UserId, user.Username, period.PeriodId, product.ProductId, unit.UnitId, percentPromoType.PromoTypeId };
        });

        AuthenticateAs(seed.UserId, seed.Username, "CREATE_PROMOTION", "DEACTIVATE_PROMOTION", "VIEW_PROMOTION_DETAILS", "CREATE_ORDER");

        // 1) إنشاء عرض خصم 20% على هذا المنتج عبر API
        var promoRes = await Client.PostAsJsonAsync("/api/promotions", new
        {
            PromoName = $"عرض اختبار {Guid.NewGuid():N}"[..22],
            PromoTypeId = seed.PromoTypeId,
            TargetId = PromotionTargetConsts.Product,
            Priority = 1,
            StartDate = DateTime.UtcNow.AddDays(-1),
            EndDate = DateTime.UtcNow.AddDays(5),
            Rules = new[] { new { ThresholdValue = 1m, RewardValue = 20m } },
            TargetItemIds = new[] { seed.ProductId }
        });
        var promoBody = await promoRes.Content.ReadAsStringAsync();
        promoRes.StatusCode.Should().Be(HttpStatusCode.Created, $"فشل إنشاء العرض: {promoBody}");
        int promoId = JsonDocument.Parse(promoBody).RootElement.GetProperty("data").GetInt32();

        (await Client.GetAsync($"/api/promotions/{promoId}")).StatusCode.Should().Be(HttpStatusCode.OK);

        // 2) بيع حبة واحدة (سعرها 1,000) -> يجب أن يتطبق العرض تلقائياً من الكاش بخصم >= 200 و PromoId == promoId!
        var order1Res = await Client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = seed.PeriodId,
            CustomerId = (int?)null,
            Notes = "بيع بالعرض",
            Details = new[] { new { UnitId = seed.UnitId, Quantity = 1m } },
            Payments = new[] { new { MethodId = PaymentMethodConsts.Cash, AccountId = 1, CurrencyId = 1, Amount = 10_000m, ReferenceNumber = (string?)null, Notes = (string?)null } }
        });
        order1Res.IsSuccessStatusCode.Should().BeTrue(await order1Res.Content.ReadAsStringAsync());
        string rec1 = JsonDocument.Parse(await order1Res.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        await ExecuteDbContextAsync(async db =>
        {
            var detail = await db.OrderDetails.FirstAsync(d => d.Order.ReceiptNumber == rec1);
            detail.PromoId.Should().Be(promoId);
            detail.DiscountAmount.Should().BeGreaterThanOrEqualTo(200m);
        });

        // 3) تعطيل العرض -> يمسح PromotionCache فوراً
        var deactRes = await Client.PutAsync($"/api/promotions/{promoId}/deactivate", null);
        deactRes.StatusCode.Should().Be(HttpStatusCode.OK, await deactRes.Content.ReadAsStringAsync());

        // 4) بيع حبة أخرى بعد التعطيل -> يجب ألا يُطبّق العرض (PromoId == null)
        var order2Res = await Client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = seed.PeriodId,
            CustomerId = (int?)null,
            Notes = "بيع بعد إيقاف العرض",
            Details = new[] { new { UnitId = seed.UnitId, Quantity = 1m } },
            Payments = new[] { new { MethodId = PaymentMethodConsts.Cash, AccountId = 1, CurrencyId = 1, Amount = 10_000m, ReferenceNumber = (string?)null, Notes = (string?)null } }
        });
        order2Res.IsSuccessStatusCode.Should().BeTrue(await order2Res.Content.ReadAsStringAsync());
        string rec2 = JsonDocument.Parse(await order2Res.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        await ExecuteDbContextAsync(async db =>
        {
            var detail = await db.OrderDetails.FirstAsync(d => d.Order.ReceiptNumber == rec2);
            detail.PromoId.Should().BeNull();
        });
    }

    // 2. الضرائب (إنشاء + تحديث النسبة وإغلاق TaxRateHistory القديم + مسح الكاش) وأسعار الصرف (تحديث السعر + مسح الكاش)
    [Fact]
    public async Task TaxClasses_And_ExchangeRates_UpdateShouldCloseOldHistoryAndRefreshCaches()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var foreignCurrency = await db.Currencies.FirstAsync(c => c.IsActive && !c.IsBase);
            var currentRate = await db.ExchangeRates.FirstOrDefaultAsync(r => r.CurrencyId == foreignCurrency.CurrencyId && r.IsCurrent && r.IsActive);
            decimal nextRate = (currentRate?.RateToLocal ?? 140m) + 1.5m;
            return new { user.UserId, user.Username, ForeignCurrencyId = foreignCurrency.CurrencyId, NextRate = nextRate };
        });

        AuthenticateAs(seed.UserId, seed.Username,
            "CREATE_TAX_CLASS", "UPDATE_TAX_CLASS", "VIEW_TAX_CLASSES", "ADD_EXCHANGE_RATE", "VIEW_RATE_HISTORY");

        // 1) إنشاء فئة ضريبية جديدة بنسبة 10% ثم تعديلها إلى 15%
        string taxName = $"ضريبة {Guid.NewGuid():N}"[..18];
        var createTaxRes = await Client.PostAsJsonAsync("/api/taxclasses", new
        {
            ClassName = taxName,
            CalculationType = TaxCalculationTypes.Percentage,
            DefaultRate = 10m,
            Description = "وصف أولي"
        });
        createTaxRes.StatusCode.Should().Be(HttpStatusCode.Created, await createTaxRes.Content.ReadAsStringAsync());
        int taxId = JsonDocument.Parse(await createTaxRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        var updateTaxRes = await Client.PutAsJsonAsync($"/api/taxclasses/{taxId}", new
        {
            ClassName = taxName,
            NewRate = 15m,
            Description = "نسبة محدثة"
        });
        updateTaxRes.StatusCode.Should().Be(HttpStatusCode.OK, await updateTaxRes.Content.ReadAsStringAsync());

        await ExecuteDbContextAsync(async db =>
        {
            var histories = await db.TaxRateHistories.Where(h => h.TaxClassId == taxId).OrderBy(h => h.TaxRateId).ToListAsync();
            histories.Should().HaveCount(2);
            histories[0].IsCurrent.Should().BeFalse();
            histories[0].EndDate.Should().NotBeNull();
            histories[1].IsCurrent.Should().BeTrue();
            histories[1].RatePercentage.Should().Be(15m);
        });

        (await Client.GetAsync($"/api/taxclasses/{taxId}/history")).StatusCode.Should().Be(HttpStatusCode.OK);

        // 2) إضافة سعر صرف جديد للعملة الأجنبية وفحص السجل التاريخي والكاش
        var addRateRes = await Client.PostAsJsonAsync($"/api/currencies/{seed.ForeignCurrencyId}/exchange-rates", new
        {
            CurrencyId = seed.ForeignCurrencyId,
            RateToLocal = seed.NextRate
        });
        addRateRes.StatusCode.Should().Be(HttpStatusCode.Created, await addRateRes.Content.ReadAsStringAsync());

        (await Client.GetAsync("/api/currencies/exchange-rates/current")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.GetAsync($"/api/currencies/{seed.ForeignCurrencyId}/exchange-rates/history")).StatusCode.Should().Be(HttpStatusCode.OK);

        await ExecuteDbContextAsync(async db =>
        {
            var activeRate = await db.ExchangeRates.SingleAsync(r => r.CurrencyId == seed.ForeignCurrencyId && r.IsCurrent && r.IsActive);
            activeRate.RateToLocal.Should().Be(seed.NextRate);
        });
    }

    // 3. عرض هرمي على القسم الجدّ/الأب + عرض BOGO (كمية 2 لا يُطبق، كمية 3 يُطبق) + إدارة Rules & Items & Update & Reactivate
    [Fact]
    public async Task Promotions_CategoryHierarchy_BogoLifecycle_RulesAndItemsManagement_ShouldWorkEndToEnd()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);
            var bogoType = await db.PromoTypes.FirstAsync(t => t.TypeName == PromoTypes.BOGO && t.IsActive);
            var percentType = await db.PromoTypes.FirstAsync(t => t.TypeName == PromoTypes.PercentDiscount && t.IsActive);
            var taxClass = await db.TaxClasses.FirstOrDefaultAsync(t => t.IsActive && t.DefaultRate == 0m && db.TaxRateHistories.Any(h => h.TaxClassId == t.TaxClassId && h.IsCurrent && h.IsActive))
                           ?? await db.TaxClasses.FirstAsync(t => t.IsActive && db.TaxRateHistories.Any(h => h.TaxClassId == t.TaxClassId && h.IsCurrent && h.IsActive));

            // بناء قسم أب وقسم فرعي تحته، ومنتجين داخل القسم الفرعي
            var parentCat = new Category { Name = $"أب عرض {Guid.NewGuid():N}"[..18], IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.Categories.Add(parentCat);
            await db.SaveChangesAsync();

            var childCat = new Category { Name = $"فرعي عرض {Guid.NewGuid():N}"[..18], ParentCategoryId = parentCat.CategoryId, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.Categories.Add(childCat);
            await db.SaveChangesAsync();

            var prod1 = new Product { Name = $"منتج بوجو {Guid.NewGuid():N}"[..22], CategoryId = childCat.CategoryId, TaxClassId = taxClass.TaxClassId, MinStockLevel = 5m, IsReturnable = true, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            var prod2 = new Product { Name = $"منتج إضافي {Guid.NewGuid():N}"[..22], CategoryId = childCat.CategoryId, TaxClassId = taxClass.TaxClassId, MinStockLevel = 5m, IsReturnable = true, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.Products.AddRange(prod1, prod2);
            await db.SaveChangesAsync();

            var unit1 = new ProductUnit { ProductId = prod1.ProductId, UnitName = "حبة", Barcode = $"BG1-{Guid.NewGuid():N}"[..16], PiecesPerUnit = 1m, CurrencyId = CurrencyConsts.YER, SalePrice = 500m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            var unit2 = new ProductUnit { ProductId = prod2.ProductId, UnitName = "حبة", Barcode = $"BG2-{Guid.NewGuid():N}"[..16], PiecesPerUnit = 1m, CurrencyId = CurrencyConsts.YER, SalePrice = 500m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.ProductUnits.AddRange(unit1, unit2);
            await db.SaveChangesAsync();

            db.ProductPriceHistories.AddRange(
                new ProductPriceHistory { UnitId = unit1.UnitId, EffectivePrice = 500m, EffectiveCost = 300m, ChangeDate = DateTime.UtcNow.AddDays(-1), IsCurrent = true, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId },
                new ProductPriceHistory { UnitId = unit2.UnitId, EffectivePrice = 500m, EffectiveCost = 300m, ChangeDate = DateTime.UtcNow.AddDays(-1), IsCurrent = true, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId });

            db.InventoryBalances.AddRange(
                new InventoryBalance { LocationId = register.LocationId, ProductId = prod1.ProductId, Quantity = 100m, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId },
                new InventoryBalance { LocationId = register.LocationId, ProductId = prod2.ProductId, Quantity = 100m, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId });

            var period = new Period { RegisterId = register.RegisterId, Name = "وردية BOGO", StartDate = DateTime.UtcNow.AddHours(-1), OpenedByUserId = user.UserId, OpeningCashYer = 10_000m, IsClosed = false, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.Periods.Add(period);
            await db.SaveChangesAsync();

            return new { user.UserId, user.Username, period.PeriodId, ParentCatId = parentCat.CategoryId, Prod1Id = prod1.ProductId, Prod2Id = prod2.ProductId, Unit1Id = unit1.UnitId, BogoTypeId = bogoType.PromoTypeId, PercentTypeId = percentType.PromoTypeId };
        });

        AuthenticateAs(seed.UserId, seed.Username,
            "CREATE_PROMOTION", "UPDATE_PROMOTION", "DEACTIVATE_PROMOTION", "REACTIVATE_PROMOTION", "GET_PROMOTION_BY_ID", "CREATE_ORDER");

        // 1) إنشاء عرض BOGO (اشترِ 2 + 1 مجاناً) مرتبط بالقسم الأب (ParentCategory) -> يورثه القسم الفرعي!
        var promoRes = await Client.PostAsJsonAsync("/api/promotions", new
        {
            PromoName = $"بوجو هرمي {Guid.NewGuid():N}"[..22],
            PromoTypeId = seed.BogoTypeId,
            TargetId = PromotionTargetConsts.Category,
            Priority = 1,
            StartDate = DateTime.UtcNow.AddDays(-1),
            EndDate = DateTime.UtcNow.AddDays(5),
            Rules = new[] { new { ThresholdValue = 2m, RewardValue = 1m } },
            TargetItemIds = new[] { seed.ParentCatId }
        });
        promoRes.StatusCode.Should().Be(HttpStatusCode.Created, await promoRes.Content.ReadAsStringAsync());
        int bogoPromoId = JsonDocument.Parse(await promoRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        // 2) بيع كمية 2 فقط من المنتج في القسم الفرعي -> عرض BOGO لا يكتمل (2 < 3) فلا يطبق خصم!
        var orderQty2 = await Client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = seed.PeriodId,
            CustomerId = (int?)null,
            Notes = "كمية 2",
            Details = new[] { new { UnitId = seed.Unit1Id, Quantity = 2m } },
            Payments = new[] { new { MethodId = PaymentMethodConsts.Cash, AccountId = 1, CurrencyId = 1, Amount = 10_000m, ReferenceNumber = (string?)null, Notes = (string?)null } }
        });
        string recQty2 = JsonDocument.Parse(await orderQty2.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;
        await ExecuteDbContextAsync(async db => (await db.OrderDetails.FirstAsync(d => d.Order.ReceiptNumber == recQty2)).PromoId.Should().BeNull());

        // 3) بيع كمية 3 من المنتج في القسم الفرعي -> عرض BOGO يورثه من القسم الأب ويخصم قيمة حبة (500 ريال)!
        var orderQty3 = await Client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = seed.PeriodId,
            CustomerId = (int?)null,
            Notes = "كمية 3",
            Details = new[] { new { UnitId = seed.Unit1Id, Quantity = 3m } },
            Payments = new[] { new { MethodId = PaymentMethodConsts.Cash, AccountId = 1, CurrencyId = 1, Amount = 10_000m, ReferenceNumber = (string?)null, Notes = (string?)null } }
        });
        string recQty3 = JsonDocument.Parse(await orderQty3.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;
        await ExecuteDbContextAsync(async db =>
        {
            var detail = await db.OrderDetails.FirstAsync(d => d.Order.ReceiptNumber == recQty3);
            detail.PromoId.Should().Be(bogoPromoId);
            detail.DiscountAmount.Should().BeGreaterThanOrEqualTo(500m);
        });

        // 4) اختبار مسارات إدارة العرض الفرعية: Update + AddRule + UpdateRule + Deactivate/Reactivate Rule & Item + Deactivate/Reactivate Promo
        (await Client.PutAsJsonAsync($"/api/promotions/{bogoPromoId}", new { PromoName = $"بوجو محدث {Guid.NewGuid():N}"[..20], StartDate = DateTime.UtcNow.AddDays(-1), EndDate = DateTime.UtcNow.AddDays(10), Priority = 2 })).StatusCode.Should().Be(HttpStatusCode.OK);

        var addRuleRes = await Client.PostAsJsonAsync($"/api/promotions/{bogoPromoId}/rules", new { ThresholdValue = 4m, RewardValue = 2m });
        addRuleRes.StatusCode.Should().Be(HttpStatusCode.Created, await addRuleRes.Content.ReadAsStringAsync());
        int rule2Id = JsonDocument.Parse(await addRuleRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        (await Client.PutAsJsonAsync($"/api/promotions/{bogoPromoId}/rules/{rule2Id}", new { ThresholdValue = 6m, RewardValue = 2m })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.PutAsync($"/api/promotions/{bogoPromoId}/rules/{rule2Id}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.PutAsync($"/api/promotions/{bogoPromoId}/rules/{rule2Id}/reactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);

        // إنشاء عرض منتجات لاختبار إضافة وتعطيل وتفعيل العناصر + تعطيل وإعادة تفعيل العرض
        var prodPromoRes = await Client.PostAsJsonAsync("/api/promotions", new
        {
            PromoName = $"عرض منتجات {Guid.NewGuid():N}"[..22],
            PromoTypeId = seed.PercentTypeId,
            TargetId = PromotionTargetConsts.Product,
            Priority = 1,
            StartDate = DateTime.UtcNow.AddDays(-1),
            EndDate = DateTime.UtcNow.AddDays(5),
            Rules = new[] { new { ThresholdValue = 1m, RewardValue = 10m } },
            TargetItemIds = new[] { seed.Prod1Id }
        });
        int prodPromoId = JsonDocument.Parse(await prodPromoRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        (await Client.PostAsJsonAsync($"/api/promotions/{prodPromoId}/items", new { TargetItemIds = new[] { seed.Prod2Id } })).StatusCode.Should().Be(HttpStatusCode.Created);
        int item2Id = await ExecuteDbContextAsync(async db => (await db.PromotionItems.FirstAsync(i => i.PromoID == prodPromoId && i.ProductID == seed.Prod2Id)).PromoItemID);

        (await Client.PutAsync($"/api/promotions/{prodPromoId}/items/{item2Id}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.PutAsync($"/api/promotions/{prodPromoId}/items/{item2Id}/reactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.PutAsync($"/api/promotions/{prodPromoId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.PutAsync($"/api/promotions/{prodPromoId}/reactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // 4. أثر تحديث الضريبة وسعر الصرف على فاتورة بيع حية (Live Cache Invalidation) + الحفاظ على اللقطة التاريخية للفاتورة الأولى
    [Fact]
    public async Task LiveOrder_WhenTaxRateAndExchangeRateUpdate_ShouldRefreshCachesForNewOrderWithoutAlteringOldOrder()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);
            var category = await db.Categories.FirstAsync(
                c => c.IsActive && !db.Categories.Any(ch => ch.ParentCategoryId == c.CategoryId && ch.IsActive)); var foreignCurrency = await db.Currencies.FirstAsync(c => c.IsActive && !c.IsBase);

            var currentRateObj = await db.ExchangeRates.FirstOrDefaultAsync(r => r.CurrencyId == foreignCurrency.CurrencyId && r.IsCurrent && r.IsActive);
            decimal rate1 = currentRateObj?.RateToLocal ?? 140m;
            if (currentRateObj == null)
            {
                db.ExchangeRates.Add(new ExchangeRate { CurrencyId = foreignCurrency.CurrencyId, RateToLocal = rate1, EffectiveDate = DateTime.UtcNow.AddDays(-1), IsCurrent = true, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId });
                await db.SaveChangesAsync();
            }

            var period = new Period { RegisterId = register.RegisterId, Name = "وردية ضريبة وصرف", StartDate = DateTime.UtcNow.AddHours(-1), OpenedByUserId = user.UserId, OpeningCashYer = 10_000m, IsClosed = false, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.Periods.Add(period);
            await db.SaveChangesAsync();

            return new { user.UserId, user.Username, register.LocationId, period.PeriodId, category.CategoryId, ForeignCurrencyId = foreignCurrency.CurrencyId, Rate1 = rate1, Rate2 = rate1 + 10m };
        });

        AuthenticateAs(seed.UserId, seed.Username, "CREATE_TAX_CLASS", "UPDATE_TAX_CLASS", "ADD_EXCHANGE_RATE", "CREATE_PRODUCT", "CREATE_ORDER");

        // 1) إنشاء فئة ضريبية بنسبة 10% ومنتج مسعّر بالعملة الأجنبية (10 وحدات عملة أجنبية)
        var taxRes = await Client.PostAsJsonAsync("/api/taxclasses", new { ClassName = $"ضريبة حية {Guid.NewGuid():N}"[..18], CalculationType = TaxCalculationTypes.Percentage, DefaultRate = 10m, Description = "تست" });
        int taxId = JsonDocument.Parse(await taxRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        var prodRes = await Client.PostAsJsonAsync("/api/products", new
        {
            Name = $"منتج صرف {Guid.NewGuid():N}"[..22],
            CategoryId = seed.CategoryId,
            SupplierId = (int?)null,
            TaxClassId = taxId,
            MinStockLevel = 5m,
            ImagePath = (string?)null,
            IsReturnable = true,
            IsQuickItem = false,
            Units = new[] { new { UnitName = "حبة", Barcode = $"FX-{Guid.NewGuid():N}"[..16], PiecesPerUnit = 1m, CurrencyId = seed.ForeignCurrencyId, SalePrice = 10m, InitialCostYER = 500m } }
        });
        int prodId = JsonDocument.Parse(await prodRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        int unitId = await ExecuteDbContextAsync(async db =>
        {
            db.InventoryBalances.Add(new InventoryBalance { LocationId = seed.LocationId, ProductId = prodId, Quantity = 50m, CreatedAt = DateTime.UtcNow, CreatedBy = seed.UserId, LastModified = DateTime.UtcNow, UserModified = seed.UserId });
            await db.SaveChangesAsync();
            return (await db.ProductUnits.FirstAsync(u => u.ProductId == prodId)).UnitId;
        });

        // 2) فاتورة أولى: تأخذ الضريبة 10% وسعر الصرف Rate1
        var ord1Res = await Client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = seed.PeriodId,
            CustomerId = (int?)null,
            Notes = "قبل التحديث",
            Details = new[] { new { UnitId = unitId, Quantity = 1m } },
            Payments = new[] { new { MethodId = PaymentMethodConsts.Cash, AccountId = 1, CurrencyId = 1, Amount = 1_000_000m, ReferenceNumber = (string?)null, Notes = (string?)null } }
        });
        ord1Res.IsSuccessStatusCode.Should().BeTrue(await ord1Res.Content.ReadAsStringAsync());
        string rec1 = JsonDocument.Parse(await ord1Res.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        // 3) تحديث الضريبة إلى 15% وتحديث سعر الصرف إلى Rate2 -> مسح الكاشين تلقائياً
        (await Client.PutAsJsonAsync($"/api/taxclasses/{taxId}", new { ClassName = $"ضريبة حية {Guid.NewGuid():N}"[..18], NewRate = 15m, Description = "محدثة" })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.PostAsJsonAsync($"/api/currencies/{seed.ForeignCurrencyId}/exchange-rates", new { CurrencyId = seed.ForeignCurrencyId, RateToLocal = seed.Rate2 })).StatusCode.Should().Be(HttpStatusCode.Created);

        // 4) فاتورة ثانية: تأخذ الضريبة 15% وسعر الصرف Rate2 مع بقاء الفاتورة الأولى على 10% و Rate1!
        var ord2Res = await Client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = seed.PeriodId,
            CustomerId = (int?)null,
            Notes = "بعد التحديث",
            Details = new[] { new { UnitId = unitId, Quantity = 1m } },
            Payments = new[] { new { MethodId = PaymentMethodConsts.Cash, AccountId = 1, CurrencyId = 1, Amount = 1_000_000m, ReferenceNumber = (string?)null, Notes = (string?)null } }
        });
        ord2Res.IsSuccessStatusCode.Should().BeTrue(await ord2Res.Content.ReadAsStringAsync());
        string rec2 = JsonDocument.Parse(await ord2Res.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        await ExecuteDbContextAsync(async db =>
        {
            var d1 = await db.OrderDetails.FirstAsync(d => d.Order.ReceiptNumber == rec1);
            var d2 = await db.OrderDetails.FirstAsync(d => d.Order.ReceiptNumber == rec2);

            d1.TaxValueSnapshot.Should().Be(10m);
            d1.ExchangeRate.Should().Be(seed.Rate1);

            d2.TaxValueSnapshot.Should().Be(15m);
            d2.ExchangeRate.Should().Be(seed.Rate2);
        });
    }

    // 5. الأمان (403) + حماية الفئة الضريبية النظامية + منع تعطيل ضريبة مستخدمة في منتج نشط + رفض تعديل صرف العملة الأساسية أو تكرار نفس الصرف
    [Fact]
    public async Task PromotionsTaxesAndRates_SecurityAndProtectionConstraints_ShouldBeEnforcedOnSql()
    {
        // 1) الأمان 403 بدون صلاحيات
        AuthenticateAs(1, "viewer", "VIEW_ORDERS");
        (await Client.PostAsJsonAsync("/api/promotions", new { PromoName = "test", PromoTypeId = 1, TargetId = 3, Priority = 1, StartDate = DateTime.UtcNow, EndDate = DateTime.UtcNow.AddDays(1), Rules = new[] { new { ThresholdValue = 1m, RewardValue = 10m } }, TargetItemIds = new[] { 1 } })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Client.PostAsJsonAsync("/api/taxclasses", new { ClassName = "test", CalculationType = "PERCENTAGE", DefaultRate = 5m })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Client.PostAsJsonAsync("/api/currencies/3/exchange-rates", new { CurrencyId = 3, RateToLocal = 150m })).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var category = await db.Categories.FirstAsync(
                c => c.IsActive && !db.Categories.Any(ch => ch.ParentCategoryId == c.CategoryId && ch.IsActive)); var sysTax = await db.TaxClasses.FirstOrDefaultAsync(t => t.IsSystem && t.IsActive);
            var foreignCurr = await db.Currencies.FirstAsync(c => c.IsActive && !c.IsBase);
            var currentForeignRate = await db.ExchangeRates.FirstOrDefaultAsync(r => r.CurrencyId == foreignCurr.CurrencyId && r.IsCurrent && r.IsActive);
            return new { user.UserId, user.Username, category.CategoryId, SysTax = sysTax, ForeignCurrId = foreignCurr.CurrencyId, CurrentRate = currentForeignRate?.RateToLocal };
        });

        AuthenticateAs(seed.UserId, seed.Username,
            "CREATE_TAX_CLASS", "UPDATE_TAX_CLASS", "DEACTIVATE_TAX_CLASS", "REACTIVATE_TAX_CLASS", "CREATE_PRODUCT", "ADD_EXCHANGE_RATE");

        // 2) حماية الفئة النظامية (IsSystem = true) من تغيير الاسم أو التعطيل
        if (seed.SysTax != null)
        {
            (await Client.PutAsJsonAsync($"/api/taxclasses/{seed.SysTax.TaxClassId}", new { ClassName = "اسم جديد مرفوض", NewRate = seed.SysTax.DefaultRate })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await Client.PutAsync($"/api/taxclasses/{seed.SysTax.TaxClassId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        // 3) منع تعطيل فئة ضريبية مستخدمة في منتج نشط -> ثم نجاح التعطيل والتفعيل عند خلوها
        var taxRes = await Client.PostAsJsonAsync("/api/taxclasses", new { ClassName = $"ضريبة حماية {Guid.NewGuid():N}"[..18], CalculationType = TaxCalculationTypes.Percentage, DefaultRate = 5m });
        int customTaxId = JsonDocument.Parse(await taxRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        await Client.PostAsJsonAsync("/api/products", new
        {
            Name = $"منتج ضريبة {Guid.NewGuid():N}"[..22],
            CategoryId = seed.CategoryId,
            SupplierId = (int?)null,
            TaxClassId = customTaxId,
            MinStockLevel = 5m,
            ImagePath = (string?)null,
            IsReturnable = true,
            IsQuickItem = false,
            Units = new[] { new { UnitName = "حبة", Barcode = $"TX-{Guid.NewGuid():N}"[..16], PiecesPerUnit = 1m, CurrencyId = CurrencyConsts.YER, SalePrice = 100m } }
        });

        // فشل التعطيل لوجود منتج نشط يستخدمها
        (await Client.PutAsync($"/api/taxclasses/{customTaxId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // ضريبة فارغة تقبل التعطيل والتفعيل بنجاح
        var emptyTaxRes = await Client.PostAsJsonAsync("/api/taxclasses", new { ClassName = $"ضريبة فارغة {Guid.NewGuid():N}"[..18], CalculationType = TaxCalculationTypes.Exempt, DefaultRate = 0m });
        int emptyTaxId = JsonDocument.Parse(await emptyTaxRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();
        (await Client.PutAsync($"/api/taxclasses/{emptyTaxId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.PutAsync($"/api/taxclasses/{emptyTaxId}/reactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);

        // 4) رفض إضافة سعر صرف للعملة الأساسية YER = 1 ورفض تكرار نفس السعر الحالي
        (await Client.PostAsJsonAsync($"/api/currencies/{CurrencyConsts.YER}/exchange-rates", new { CurrencyId = CurrencyConsts.YER, RateToLocal = 500m })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        if (seed.CurrentRate.HasValue)
        {
            (await Client.PostAsJsonAsync($"/api/currencies/{seed.ForeignCurrId}/exchange-rates", new { CurrencyId = seed.ForeignCurrId, RateToLocal = seed.CurrentRate.Value })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }
    }
}