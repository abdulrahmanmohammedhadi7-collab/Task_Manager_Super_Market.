using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.IntegrationTests.Infrastructure;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Api.IntegrationTests.Catalog;

public class CatalogAndOpeningBalancesIntegrationTests : IntegrationTestBase
{
    public CatalogAndOpeningBalancesIntegrationTests(CustomWebApplicationFactory factory) : base(factory) { }

    // 1. رحلة الكتالوج الكاملة عبر HTTP: إنشاء قسم رئيسي + فرعي -> منع الحلقة الدائرية (400) -> إنشاء منتج بوحدتين -> منع تفريع قسم عليه منتجات (409) -> تحديث سعر الوحدة -> منع تعطيل منتج عليه رصيد (409)
    [Fact]
    public async Task Catalog_CategoriesProductsUnitsAndPriceHistory_ShouldEnforceAllTreeAndStockRulesViaHttp()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var location = await db.Locations.FirstAsync(l => l.IsActive);
            var taxClass = await db.TaxClasses.FirstAsync(t => t.IsActive);
            return new { user.UserId, user.Username, location.LocationId, taxClass.TaxClassId };
        });

        AuthenticateAs(seed.UserId, seed.Username,
            "CREATE_CATEGORY", "UPDATE_CATEGORY", "VIEW_CATEGORY_TREE",
            "CREATE_PRODUCT", "DEACTIVATE_PRODUCT", "UPDATE_PRODUCT_UNIT", "VIEW_UNIT_BY_BARCODE");

        // 1) إنشاء قسم رئيسي ثم قسم فرعي تحته
        var rootRes = await Client.PostAsJsonAsync("/api/categories", new { Name = $"أغذية {Guid.NewGuid():N}"[..18], ParentCategoryId = (int?)null });
        rootRes.StatusCode.Should().Be(HttpStatusCode.Created, await rootRes.Content.ReadAsStringAsync());
        int rootCatId = JsonDocument.Parse(await rootRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        var leafRes = await Client.PostAsJsonAsync("/api/categories", new { Name = $"ألبان {Guid.NewGuid():N}"[..18], ParentCategoryId = (int?)rootCatId });
        leafRes.StatusCode.Should().Be(HttpStatusCode.Created, await leafRes.Content.ReadAsStringAsync());
        int leafCatId = JsonDocument.Parse(await leafRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        // 2) محاولة نقل القسم الرئيسي تحت ابنه (حلقة دائرية!) -> مرفوض 400
        var cycleRes = await Client.PutAsJsonAsync($"/api/categories/{rootCatId}", new { Name = $"أغذية معدل {Guid.NewGuid():N}"[..18], ParentCategoryId = (int?)leafCatId });
        cycleRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 3) إنشاء منتج بوحدتين (حبة معامل 1 + كرتون معامل 12) تحت القسم الفرعي النهائي
        string baseBarcode = $"BC1-{Guid.NewGuid():N}"[..16];
        string cartonBarcode = $"BC12-{Guid.NewGuid():N}"[..16];

        var prodRes = await Client.PostAsJsonAsync("/api/products", new
        {
            Name = $"حليب كتالوج {Guid.NewGuid():N}"[..22],
            CategoryId = leafCatId,
            SupplierId = (int?)null,
            TaxClassId = seed.TaxClassId,
            MinStockLevel = 5m,
            ImagePath = (string?)null,
            IsReturnable = true,
            IsQuickItem = false,
            Units = new[]
            {
                new { UnitName = "حبة", Barcode = baseBarcode, PiecesPerUnit = 1m, CurrencyId = CurrencyConsts.YER, SalePrice = 500m, InitialCostYER = 350m },
                new { UnitName = "كرتون", Barcode = cartonBarcode, PiecesPerUnit = 12m, CurrencyId = CurrencyConsts.YER, SalePrice = 5_500m, InitialCostYER = 4_000m }
            }
        });
        prodRes.StatusCode.Should().Be(HttpStatusCode.Created, await prodRes.Content.ReadAsStringAsync());
        int productId = JsonDocument.Parse(await prodRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        // 4) محاولة تفريع قسم جديد تحت القسم الذي يحتوي الآن على منتج نشط -> مرفوض 409 (Leaf Category Rule)
        var subUnderLeafRes = await Client.PostAsJsonAsync("/api/categories", new { Name = $"فرع مرفوض {Guid.NewGuid():N}"[..18], ParentCategoryId = (int?)leafCatId });
        subUnderLeafRes.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 5) تحديث سعر البيع للوحدة الأساسية -> يغلق السجل القديم في ProductPriceHistory ويفتح جديداً بنفس التكلفة 350
        int baseUnitId = await ExecuteDbContextAsync(async db =>
            (await db.ProductUnits.FirstAsync(u => u.ProductId == productId && u.PiecesPerUnit == 1m)).UnitId);

        var updUnitRes = await Client.PutAsJsonAsync($"/api/products/{productId}/units/{baseUnitId}", new
        {
            UnitName = "حبة",
            Barcode = baseBarcode,
            PiecesPerUnit = 1m,
            CurrencyId = CurrencyConsts.YER,
            SalePrice = 600m
        });
        updUnitRes.StatusCode.Should().Be(HttpStatusCode.OK, await updUnitRes.Content.ReadAsStringAsync());

        await ExecuteDbContextAsync(async db =>
        {
            var histories = await db.ProductPriceHistories.Where(h => h.UnitId == baseUnitId).OrderBy(h => h.HistoryId).ToListAsync();
            histories.Should().HaveCount(2);
            histories[0].IsCurrent.Should().BeFalse();
            histories[1].IsCurrent.Should().BeTrue();
            histories[1].EffectivePrice.Should().Be(600m);
            histories[1].EffectiveCost.Should().Be(350m);
        });

        // فحص البحث بالباركود وشجرة الأقسام
        (await Client.GetAsync($"/api/products/barcode/{baseBarcode}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.GetAsync("/api/categories")).StatusCode.Should().Be(HttpStatusCode.OK);

        // 6) إضافة رصيد مخزون 10 ثم محاولة تعطيل المنتج -> مرفوض 409 Conflict!
        await ExecuteDbContextAsync(async db =>
        {
            db.InventoryBalances.Add(new InventoryBalance { LocationId = seed.LocationId, ProductId = productId, Quantity = 10m, CreatedAt = DateTime.UtcNow, CreatedBy = seed.UserId, LastModified = DateTime.UtcNow, UserModified = seed.UserId });
            await db.SaveChangesAsync();
        });

        (await Client.PutAsync($"/api/products/{productId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    // 2. رحلة الأرصدة الافتتاحية للعميل عبر HTTP: منع العملة الأجنبية للعميل (400) -> إنشاء باليمني -> فحص SQL View -> تعديل -> تعطيل وتصفير View
    [Fact]
    public async Task OpeningBalances_CustomerLifecycle_ShouldEnforceYemeniOnlyAndSyncCustomerBalanceView()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var foreignCurrency = await db.Currencies.FirstAsync(c => c.IsActive && !c.IsBase);
            return new { user.UserId, user.Username, ForeignCurrencyId = foreignCurrency.CurrencyId };
        });

        AuthenticateAs(seed.UserId, seed.Username,
            "CREATE_CUSTOMER", "ADD_OPENING_BALANCE", "UPDATE_OPENING_BALANCE", "DEACTIVATE_OPENING_BALANCE", "VIEW_CUSTOMER_BY_ID", "VIEW_CUSTOMER_OPENING_BALANCES");

        // 1) إنشاء عميل عبر API
        var custRes = await Client.PostAsJsonAsync("/api/customers", new
        {
            Name = $"عميل افتتاحي {Guid.NewGuid():N}"[..22],
            Phone = $"77{Random.Shared.Next(1000000, 9999999)}",
            CreditLimit = 100_000m
        });
        custRes.IsSuccessStatusCode.Should().BeTrue(await custRes.Content.ReadAsStringAsync());
        int customerId = JsonDocument.Parse(await custRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        // 2) رفض رصيد افتتاحي للعميل بعملة أجنبية (400)
        var badCurrRes = await Client.PostAsJsonAsync($"/api/customers/{customerId}/opening-balances", new
        {
            CurrencyId = seed.ForeignCurrencyId,
            Amount = 1_000m
        });
        badCurrRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 3) إنشاء رصيد افتتاحي باليمني = 5,000 -> فحص ViewCustomerFullDetails
        var addObRes = await Client.PostAsJsonAsync($"/api/customers/{customerId}/opening-balances", new
        {
            CurrencyId = CurrencyConsts.YER,
            Amount = 5_000m
        });
        addObRes.StatusCode.Should().Be(HttpStatusCode.Created, await addObRes.Content.ReadAsStringAsync());
        int balanceId = JsonDocument.Parse(await addObRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        await ExecuteDbContextAsync(async db =>
        {
            (await db.ViewCustomerFullDetails.FirstAsync(v => v.CustomerId == customerId)).NetBalance.Should().Be(5_000m);
        });

        // 4) تعديل الرصيد الافتتاحي إلى 7,500 -> فحص SQL View
        var updObRes = await Client.PutAsJsonAsync($"/api/customers/{customerId}/opening-balances/{balanceId}", new { Amount = 7_500m });
        updObRes.StatusCode.Should().Be(HttpStatusCode.OK, await updObRes.Content.ReadAsStringAsync());

        await ExecuteDbContextAsync(async db =>
        {
            (await db.ViewCustomerFullDetails.FirstAsync(v => v.CustomerId == customerId)).NetBalance.Should().Be(7_500m);
        });

        // 5) تعطيل الرصيد الافتتاحي -> يعود رصيد العميل في الـ SQL View إلى 0!
        var deactObRes = await Client.PutAsync($"/api/customers/{customerId}/opening-balances/{balanceId}/deactivate", null);
        deactObRes.StatusCode.Should().Be(HttpStatusCode.OK, await deactObRes.Content.ReadAsStringAsync());

        await ExecuteDbContextAsync(async db =>
        {
            (await db.ViewCustomerFullDetails.FirstAsync(v => v.CustomerId == customerId)).NetBalance.Should().Be(0m);
        });

        (await Client.GetAsync($"/api/customers/{customerId}/opening-balances")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // 3. شجرة الأقسام: منع تعطيل قسم به منتجات -> التعطيل المتسلسل للأب والابن الفارغين -> منع تفعيل الابن قبل الأب -> تفعيل الأب فالابن + كل مسارات GET
    [Fact]
    public async Task Categories_CascadeDeactivate_BlockChildReactivateBeforeParent_And_Queries_ShouldWorkOnSql()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var taxClass = await db.TaxClasses.FirstAsync(t => t.IsActive);
            return new { user.UserId, user.Username, taxClass.TaxClassId };
        });

        AuthenticateAs(seed.UserId, seed.Username,
            "CREATE_CATEGORY", "DEACTIVATE_CATEGORY", "REACTIVATE_CATEGORY",
            "VIEW_LEAF_CATEGORIES", "VIEW_CATEGORY_TREE", "VIEW_ACTIVE_ROOTS", "VIEW_ACTIVE_SUBS", "VIEW_DEACTIVATED_CATEGORIES", "VIEW_CATEGORY_BY_ID",
            "CREATE_PRODUCT", "DEACTIVATE_PRODUCT");

        // 1) بناء شجرة من 3 مستويات: جد -> أب -> حفيد
        int grandId = JsonDocument.Parse(await (await Client.PostAsJsonAsync("/api/categories", new { Name = $"جد {Guid.NewGuid():N}"[..16], ParentCategoryId = (int?)null })).Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();
        int parentId = JsonDocument.Parse(await (await Client.PostAsJsonAsync("/api/categories", new { Name = $"أب {Guid.NewGuid():N}"[..16], ParentCategoryId = (int?)grandId })).Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();
        int childId = JsonDocument.Parse(await (await Client.PostAsJsonAsync("/api/categories", new { Name = $"حفيد {Guid.NewGuid():N}"[..16], ParentCategoryId = (int?)parentId })).Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        // 2) إضافة منتج تحت الحفيد -> محاولة تعطيل الجدّ يجب أن تُرفض لوجود منتج نشط في أحد فروعه!
        var prodRes = await Client.PostAsJsonAsync("/api/products", new
        {
            Name = $"منتج شجرة {Guid.NewGuid():N}"[..20],
            CategoryId = childId,
            SupplierId = (int?)null,
            TaxClassId = seed.TaxClassId,
            MinStockLevel = 5m,
            ImagePath = (string?)null,
            IsReturnable = true,
            IsQuickItem = false,
            Units = new[] { new { UnitName = "حبة", Barcode = $"TR-{Guid.NewGuid():N}"[..16], PiecesPerUnit = 1m, CurrencyId = CurrencyConsts.YER, SalePrice = 100m } }
        });
        int prodId = JsonDocument.Parse(await prodRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        (await Client.PutAsync($"/api/categories/{grandId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 3) تعطيل المنتج (رصيده 0) -> الآن يتعطل الجدّ والأب والحفيد معاً بضربة واحدة!
        (await Client.PutAsync($"/api/products/{prodId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.PutAsync($"/api/categories/{grandId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);

        await ExecuteDbContextAsync(async db =>
        {
            var statuses = await db.Categories.Where(c => c.CategoryId == grandId || c.CategoryId == parentId || c.CategoryId == childId).Select(c => c.IsActive).ToListAsync();
            statuses.Should().OnlyContain(isActive => !isActive);
        });

        // 4) منع تفعيل الابن قبل الأب -> ثم تفعيل الجدّ ثم الأب ثم الحفيد بنجاح
        (await Client.PutAsync($"/api/categories/{parentId}/reactivate", null)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.PutAsync($"/api/categories/{grandId}/reactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.PutAsync($"/api/categories/{parentId}/reactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.PutAsync($"/api/categories/{childId}/reactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);

        // 5) فحص كل مسارات GET للأقسام
        var leafNodesRes = await Client.GetAsync("/api/categories/leaf-nodes");

        leafNodesRes.StatusCode.Should().Be(
            HttpStatusCode.OK,
            await leafNodesRes.Content.ReadAsStringAsync()); (await Client.GetAsync("/api/categories/active/roots")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.GetAsync($"/api/categories/{grandId}/active/subs")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.GetAsync("/api/categories/deactivated")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.GetAsync($"/api/categories/{grandId}")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // 4. حماية الوحدات والمنتجات: منع تعطيل الوحدة الأساسية (409) -> منع إضافة وحدة أساسية ثانية (409) -> منع تغيير PiecesPerUnit بعد البيع -> تعطيل/تفعيل وحدة فرعية ومنتج + كل مسارات GET
    [Fact]
    public async Task ProductsAndUnits_BaseUnitProtection_UsedUnitLock_ReactivateAndQueries_ShouldWorkEndToEnd()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);
            var category = await db.Categories.FirstAsync(
                c => c.IsActive && !db.Categories.Any(ch => ch.ParentCategoryId == c.CategoryId && ch.IsActive)); var taxClass = await db.TaxClasses.FirstOrDefaultAsync(t => t.IsActive && db.TaxRateHistories.Any(h => h.TaxClassId == t.TaxClassId && h.IsCurrent && h.IsActive))
                           ?? await db.TaxClasses.FirstAsync(t => t.IsActive);

            var period = new Period { RegisterId = register.RegisterId, Name = "وردية حماية وحدة", StartDate = DateTime.UtcNow.AddHours(-1), OpenedByUserId = user.UserId, OpeningCashYer = 10_000m, IsClosed = false, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.Periods.Add(period);
            await db.SaveChangesAsync();

            return new { user.UserId, user.Username, register.LocationId, period.PeriodId, category.CategoryId, taxClass.TaxClassId };
        });

        AuthenticateAs(seed.UserId, seed.Username,
      "CREATE_PRODUCT", "UPDATE_PRODUCT", "DEACTIVATE_PRODUCT", "REACTIVATE_PRODUCT",
      "VIEW_PRODUCT_BY_ID", "MANAGE_PRODUCTS_SEARCH", "VIEW_QUICK_ITEMS", "VIEW_LOW_STOCK",
      "CREATE_PRODUCT_UNIT", "UPDATE_PRODUCT_UNIT", "DEACTIVATE_PRODUCT_UNIT", "REACTIVATE_PRODUCT_UNIT",
      "VIEW_UNITS_BY_PRODUVT_ID", "CREATE_ORDER", "VIEW_PRODUCT_UNITS_PRICE_HISTORY");

        // 1) إنشاء منتج بوحدة أساسية (حبة = 1) بتكلفة مبدئية 100
        string baseBarcode = $"BU-{Guid.NewGuid():N}"[..16];
        var prodRes = await Client.PostAsJsonAsync("/api/products", new
        {
            Name = $"منتج وحدات {Guid.NewGuid():N}"[..22],
            CategoryId = seed.CategoryId,
            SupplierId = (int?)null,
            TaxClassId = seed.TaxClassId,
            MinStockLevel = 5m,
            ImagePath = (string?)null,
            IsReturnable = true,
            IsQuickItem = true,
            Units = new[] { new { UnitName = "حبة", Barcode = baseBarcode, PiecesPerUnit = 1m, CurrencyId = CurrencyConsts.YER, SalePrice = 200m, InitialCostYER = 100m } }
        });
        int prodId = JsonDocument.Parse(await prodRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();
        int baseUnitId = await ExecuteDbContextAsync(async db => (await db.ProductUnits.FirstAsync(u => u.ProductId == prodId)).UnitId);

        // 2) منع تعطيل الوحدة الأساسية (معامل 1) لمنتج نشط (409) + منع إضافة وحدة أساسية ثانية بمعامل 1 (409)
        (await Client.PutAsync($"/api/products/units/{baseUnitId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Client.PostAsJsonAsync($"/api/products/{prodId}/units", new { UnitName = "قطعة", Barcode = $"BU2-{Guid.NewGuid():N}"[..16], PiecesPerUnit = 1m, CurrencyId = CurrencyConsts.YER, SalePrice = 200m })).StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 3) إضافة وحدة فرعية (شدة = 6) -> تعطيلها ثم إعادة تفعيلها -> تعديل المنتج الأساسي
        string packBarcode = $"PK6-{Guid.NewGuid():N}"[..16];
        var addPackRes = await Client.PostAsJsonAsync($"/api/products/{prodId}/units", new { UnitName = "شدة", Barcode = packBarcode, PiecesPerUnit = 6m, CurrencyId = CurrencyConsts.YER, SalePrice = 1_100m });
        addPackRes.StatusCode.Should().Be(HttpStatusCode.Created, await addPackRes.Content.ReadAsStringAsync());
        int packUnitId = JsonDocument.Parse(await addPackRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        (await Client.PutAsync($"/api/products/units/{packUnitId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.PutAsync($"/api/products/units/{packUnitId}/reactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.PutAsJsonAsync($"/api/products/{prodId}", new { Name = $"منتج وحدات محدث {Guid.NewGuid():N}"[..22], CategoryId = seed.CategoryId, SupplierId = (int?)null, TaxClassId = seed.TaxClassId, MinStockLevel = 8m, ImagePath = (string?)null, IsReturnable = true, IsQuickItem = true })).StatusCode.Should().Be(HttpStatusCode.OK);

        // 4) بيع حبة واحدة من الوحدة الأساسية -> بعدها يُمنع تغيير معامل التحويل للوحدة (409)!
        await ExecuteDbContextAsync(async db =>
        {
            db.InventoryBalances.Add(new InventoryBalance { LocationId = seed.LocationId, ProductId = prodId, Quantity = 10m, CreatedAt = DateTime.UtcNow, CreatedBy = seed.UserId, LastModified = DateTime.UtcNow, UserModified = seed.UserId });
            await db.SaveChangesAsync();
        });

        var saleRes = await Client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = seed.PeriodId,
            CustomerId = (int?)null,
            Notes = "بيع لقفل الوحدة",
            Details = new[] { new { UnitId = baseUnitId, Quantity = 1m } },
            Payments = new[] { new { MethodId = PaymentMethodConsts.Cash, AccountId = 1, CurrencyId = 1, Amount = 10_000m, ReferenceNumber = (string?)null, Notes = (string?)null } }
        });
        saleRes.IsSuccessStatusCode.Should().BeTrue(await saleRes.Content.ReadAsStringAsync());

        (await Client.PutAsJsonAsync($"/api/products/{prodId}/units/{baseUnitId}", new { UnitName = "حبة", Barcode = baseBarcode, PiecesPerUnit = 2m, CurrencyId = CurrencyConsts.YER, SalePrice = 200m })).StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 5) فحص كل مسارات GET للمنتجات والوحدات
        (await Client.GetAsync($"/api/products/{prodId}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.GetAsync("/api/products/search?pageNumber=1&pageSize=10")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.GetAsync("/api/products/quick-items")).StatusCode.Should().Be(HttpStatusCode.OK);
        var lowStockRes = await Client.GetAsync("/api/products/low-stock");

        lowStockRes.StatusCode.Should().Be(
            HttpStatusCode.OK,
            await lowStockRes.Content.ReadAsStringAsync()); (await Client.GetAsync($"/api/products/{prodId}/units")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.GetAsync($"/api/products/units/{baseUnitId}/price-history")).StatusCode.Should().Be(HttpStatusCode.OK);

        // 6) منتج بدون رصيد يُعطل ثم يُعاد تفعيله بنجاح
        var emptyProdRes = await Client.PostAsJsonAsync("/api/products", new
        {
            Name = $"منتج للتعطيل {Guid.NewGuid():N}"[..22],
            CategoryId = seed.CategoryId,
            SupplierId = (int?)null,
            TaxClassId = seed.TaxClassId,
            MinStockLevel = 5m,
            ImagePath = (string?)null,
            IsReturnable = true,
            IsQuickItem = false,
            Units = new[] { new { UnitName = "حبة", Barcode = $"EMP-{Guid.NewGuid():N}"[..16], PiecesPerUnit = 1m, CurrencyId = CurrencyConsts.YER, SalePrice = 100m } }
        });
        int emptyProdId = JsonDocument.Parse(await emptyProdRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();
        (await Client.PutAsync($"/api/products/{emptyProdId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.PutAsync($"/api/products/{emptyProdId}/reactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // 5. الأرصدة الافتتاحية: تعدد عملات المورد (YER + SAR) + منع تكرار نفس العملة + منع التعديل/التعطيل بعد وجود فاتورة + منع تعطيل عميل/مورد برصيد غير صفري + الأمان 403
    [Fact]
    public async Task OpeningBalances_MultiCurrencySupplier_BlockModifyAfterTransactions_And_PartyDeactivateProtection()
    {
        // 1) الأمان 403
        AuthenticateAs(1, "viewer", "VIEW_ORDERS");
        (await Client.PostAsJsonAsync("/api/categories", new { Name = "ممنوع" })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Client.PostAsJsonAsync("/api/customers/1/opening-balances", new { CurrencyId = 1, Amount = 100m })).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);
            var category = await db.Categories.FirstAsync(
                c => c.IsActive && !db.Categories.Any(ch => ch.ParentCategoryId == c.CategoryId && ch.IsActive)); var taxClass = await db.TaxClasses.FirstOrDefaultAsync(t => t.IsActive && db.TaxRateHistories.Any(h => h.TaxClassId == t.TaxClassId && h.IsCurrent && h.IsActive))
                           ?? await db.TaxClasses.FirstAsync(t => t.IsActive);
            var foreignCurrency = await db.Currencies.FirstAsync(c => c.IsActive && !c.IsBase);

            var prod = new Product { Name = $"منتج قفل {Guid.NewGuid():N}"[..20], CategoryId = category.CategoryId, TaxClassId = taxClass.TaxClassId, MinStockLevel = 5m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.Products.Add(prod);
            await db.SaveChangesAsync();

            var unit = new ProductUnit { ProductId = prod.ProductId, UnitName = "حبة", Barcode = $"OB-{Guid.NewGuid():N}"[..16], PiecesPerUnit = 1m, CurrencyId = 1, SalePrice = 500m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.ProductUnits.Add(unit);
            await db.SaveChangesAsync();

            db.ProductPriceHistories.Add(new ProductPriceHistory { UnitId = unit.UnitId, EffectivePrice = 500m, EffectiveCost = 300m, ChangeDate = DateTime.UtcNow.AddDays(-1), IsCurrent = true, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId });
            db.InventoryBalances.Add(new InventoryBalance { LocationId = register.LocationId, ProductId = prod.ProductId, Quantity = 20m, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId });

            var period = new Period { RegisterId = register.RegisterId, Name = "وردية قفل افتتاحي", StartDate = DateTime.UtcNow.AddHours(-1), OpenedByUserId = user.UserId, OpeningCashYer = 10_000m, IsClosed = false, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.Periods.Add(period);
            await db.SaveChangesAsync();

            return new { user.UserId, user.Username, period.PeriodId, unit.UnitId, ForeignCurrencyId = foreignCurrency.CurrencyId };
        });

        AuthenticateAs(seed.UserId, seed.Username,
     "CREATE_SUPPLIER", "DEACTIVATE_SUPPLIER", "CREATE_CUSTOMER", "DEACTIVATE_CUSTOMER",
     "ADD_OPENING_BALANCE", "CREATE_OPENING_BALANCE", "UPDATE_OPENING_BALANCE", "DEACTIVATE_OPENING_BALANCE", "CREATE_ORDER");

        // 2) إنشاء مورد + رصيدين افتتاحيين (باليمني + بالعملة الأجنبية) + منع تكرار نفس العملة + منع تعطيل المورد (رصيده غير صفري)
        var supRes = await Client.PostAsJsonAsync("/api/suppliers", new { Name = $"مورد افتتاحي {Guid.NewGuid():N}"[..22], Phone = $"77{Random.Shared.Next(1000000, 9999999)}", Notes = "مورد", DefaultCurrencyId = seed.ForeignCurrencyId });
        int supId = JsonDocument.Parse(await supRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        (await Client.PostAsJsonAsync($"/api/suppliers/{supId}/opening-balances", new { CurrencyId = CurrencyConsts.YER, Amount = 1_000m })).StatusCode.Should().Be(HttpStatusCode.Created);
        (await Client.PostAsJsonAsync($"/api/suppliers/{supId}/opening-balances", new { CurrencyId = seed.ForeignCurrencyId, Amount = 500m })).StatusCode.Should().Be(HttpStatusCode.Created);
        (await Client.PostAsJsonAsync($"/api/suppliers/{supId}/opening-balances", new { CurrencyId = seed.ForeignCurrencyId, Amount = 200m })).StatusCode.Should().Be(HttpStatusCode.BadRequest); // تكرار نفس العملة

        (await Client.PutAsync($"/api/suppliers/{supId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 3) إنشاء عميل + رصيد افتتاحي 2,000 + منع تعطيل العميل + إصدار فاتورة آجلة للعميل -> بعدها يُمنع تعديل أو تعطيل الرصيد الافتتاحي!
        var custRes = await Client.PostAsJsonAsync("/api/customers", new { Name = $"عميل قفل {Guid.NewGuid():N}"[..20], Phone = $"77{Random.Shared.Next(1000000, 9999999)}", CreditLimit = 50_000m });
        int custId = JsonDocument.Parse(await custRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        var obRes = await Client.PostAsJsonAsync($"/api/customers/{custId}/opening-balances", new { CurrencyId = CurrencyConsts.YER, Amount = 2_000m });
        int obId = JsonDocument.Parse(await obRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        // منع تعطيل العميل لأن رصيده غير مصفّر
        (await Client.PutAsync($"/api/customers/{custId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // إنشاء فاتورة للعميل -> بمجرد وجود حركة مالية، يُقفل تعديل أو تعطيل الرصيد الافتتاحي (400)!
        var ordRes = await Client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = seed.PeriodId,
            CustomerId = custId,
            Notes = "فاتورة تقفل الافتتاحي",
            Details = new[] { new { UnitId = seed.UnitId, Quantity = 1m } },
            Payments = (object?)null
        });
        ordRes.IsSuccessStatusCode.Should().BeTrue(await ordRes.Content.ReadAsStringAsync());

        (await Client.PutAsJsonAsync($"/api/customers/{custId}/opening-balances/{obId}", new { Amount = 9_999m })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.PutAsync($"/api/customers/{custId}/opening-balances/{obId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}