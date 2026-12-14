using Api.IntegrationTests.Simulation3M.Infrastructure;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Inferastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit.Abstractions;
using static Api.IntegrationTests.Simulation3M.Infrastructure.SimulationRegistry;

namespace Api.IntegrationTests.Simulation3M.Phases;

[Collection("IntegrationTests")]
[Trait("Category", "Sim3M")]
[Trait("Phase", "Phase4")]
public class Phase4CatalogUnitsTests : IClassFixture<SimulationWebApplicationFactory>
{
    private readonly SimulationWebApplicationFactory _factory;
    private readonly ITestOutputHelper _output;

    public Phase4CatalogUnitsTests(
        SimulationWebApplicationFactory factory,
        ITestOutputHelper output)
    {
        _factory = factory;
        _output = output;
    }

    // يفحص Phase 4 بالكامل عبر الـ API الحقيقي على SuperMarketDB_Tests:
    // إنشاء 100 قسم شجري (10 رئيسية + 90 Leaf)، 1,000 منتج متنوع الأسعار والعملات والضرائب والوحدات (حبة/درزن/كرتون/باكيت/كيلو/لتر)،
    // اختبارات الحماية (منع ربط قسم رئيسي، منع تكرار الباركود، منع وحدة أساسية مكررة)، واختبار التحويل الفعلي بين الوحدات في الشراء والبيع!
    [Fact]
    public async Task Phase4_Create100Categories_1000Products_MultipleUnits_AndVerifyUnitConversionRules()
    {
        var sw = Stopwatch.StartNew();
        string runId = DateTime.UtcNow.ToString("HHmmss");
        string prefix = $"SIM3M_{runId}_";
        var rng = new Random(MasterSeed + 4);

        // 1) جلب الصلاحيات والمراجع الأساسية من SuperMarketDB_Tests
        User adminUser;
        List<string> allPerms;
        List<int> activeTaxClassIds;
        int branchLocationId;
        int registerId;
        int purchaseInvTypeId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            adminUser = await db.Users.AsNoTracking().FirstAsync(u => u.IsActive);
            allPerms = await db.Permissions.AsNoTracking().Where(p => p.IsActive).Select(p => p.PermissionCode).ToListAsync();
            activeTaxClassIds = await db.TaxClasses.AsNoTracking().Where(t => t.IsActive).Select(t => t.TaxClassId).ToListAsync();
            var reg = await db.Registers.AsNoTracking().FirstAsync(r => r.IsActive);
            registerId = reg.RegisterId;
            branchLocationId = reg.LocationId;
            purchaseInvTypeId = (await db.PurchaseInvoiceTypes.AsNoTracking().FirstAsync(t => t.IsActive)).InvoiceTypeId;

            // التأكد من وجود سعر صرف لـ SAR
            if (!await db.ExchangeRates.AnyAsync(e => e.CurrencyId == CurrencyConsts.SAR && e.IsCurrent && e.IsActive))
            {
                db.ExchangeRates.Add(new ExchangeRate
                {
                    CurrencyId = CurrencyConsts.SAR,
                    RateToLocal = 400m,
                    EffectiveDate = _factory.Clock.Now.AddDays(-1),
                    IsCurrent = true,
                    IsActive = true,
                    CreatedAt = _factory.Clock.Now,
                    CreatedBy = adminUser.UserId,
                    LastModified = _factory.Clock.Now,
                    UserModified = adminUser.UserId
                });
                await db.SaveChangesAsync();
                _factory.ClearAllCaches();
            }
        }

        using var adminClient = CreateAdminClient(adminUser, allPerms);

        // إنشاء مورد أساسي لربط المنتجات به عبر API
        var suppRes = await adminClient.PostAsJsonAsync("/api/suppliers", new
        {
            Name = $"{prefix}CatalogSupplier",
            Phone = SimPhoneGenerator.NextPhone(),
            Notes = "مورد كتالوج المرحلة 4",
            DefaultCurrencyId = CurrencyConsts.YER
        });
        suppRes.IsSuccessStatusCode.Should().BeTrue(await suppRes.Content.ReadAsStringAsync());
        int supplierId = ExtractId(await suppRes.Content.ReadAsStringAsync());

        // =========================================================================
        // 2) إنشاء 100 قسم شجري عبر POST /api/categories (10 أقسام رئيسية + 90 قسماً فرعياً Leaf)
        // =========================================================================
        var rootCategoryIds = new List<int>(10);
        for (int r = 1; r <= 10; r++)
        {
            var res = await adminClient.PostAsJsonAsync("/api/categories", new
            {
                Name = $"{prefix}RootCat_{r:D2}",
                ParentCategoryId = (int?)null
            });
            var body = await res.Content.ReadAsStringAsync();
            res.IsSuccessStatusCode.Should().BeTrue($"فشل إنشاء القسم الرئيسي {r}: {body}");
            rootCategoryIds.Add(ExtractId(body));
        }

        var leafCategoryIds = new ConcurrentBag<int>();
        await Parallel.ForEachAsync(
            Enumerable.Range(1, 90),
            new ParallelOptions { MaxDegreeOfParallelism = 6 },
            async (l, ct) =>
            {
                int parentId = rootCategoryIds[(l - 1) % 10];
                var res = await adminClient.PostAsJsonAsync("/api/categories", new
                {
                    Name = $"{prefix}LeafCat_{l:D3}",
                    ParentCategoryId = (int?)parentId
                }, ct);
                var body = await res.Content.ReadAsStringAsync(ct);
                res.IsSuccessStatusCode.Should().BeTrue($"فشل إنشاء القسم الفرعي {l}: {body}");
                leafCategoryIds.Add(ExtractId(body));
            });

        var leafList = leafCategoryIds.OrderBy(x => x).ToList();
        (rootCategoryIds.Count + leafList.Count).Should().Be(100);

        // التحقق من قاعدة Leaf Category عبر GET /api/categories/leaf-nodes
        var leafNodesRes = await adminClient.GetAsync("/api/categories/leaf-nodes");
        leafNodesRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // اختبار سلبي: رفض ربط منتج بقسم رئيسي (غير Leaf)!
        var nonLeafAttempt = await adminClient.PostAsJsonAsync("/api/products", new
        {
            Name = $"{prefix}InvalidParentProduct",
            CategoryId = rootCategoryIds[0], // قسم رئيسي له أبناء -> يجب رفضه!
            SupplierId = supplierId,
            TaxClassId = activeTaxClassIds[0],
            MinStockLevel = 5m,
            ImagePath = (string?)null,
            IsReturnable = true,
            IsQuickItem = false,
            Units = new[]
            {
                new { UnitName = "حبة", Barcode = $"NL{runId}001", PiecesPerUnit = 1m, CurrencyId = CurrencyConsts.YER, SalePrice = 500m, InitialCostYER = 300m }
            }
        });
        nonLeafAttempt.IsSuccessStatusCode.Should().BeFalse("لا يجوز ربط منتج بقسم رئيسي له أقسام فرعية!");

        // =========================================================================
        // 3) إنشاء 1,000 منتج متنوع عبر POST /api/products (الأسعار 200..25000، عملات YER/SAR، ضرائب متنوعة، وحدات متعددة!)
        // =========================================================================
        string[] baseUnitNames = { "حبة", "كيلو", "لتر", "باكيت" };
        decimal[] priceTiersYER = { 200m, 350m, 500m, 1_000m, 2_500m, 5_000m, 12_000m, 25_000m };

        var createdProducts = new ConcurrentBag<(int Index, int ProductId, string BaseBarcode, string? CartonBarcode)>();
        var errors = new ConcurrentBag<string>();

        await Parallel.ForEachAsync(
            Enumerable.Range(1, 1000),
            new ParallelOptions { MaxDegreeOfParallelism = 8 },
            async (i, ct) =>
            {
                int catId = leafList[(i - 1) % leafList.Count];
                int taxId = activeTaxClassIds[(i - 1) % activeTaxClassIds.Count];
                bool isSarPriced = i % 10 == 0; // 10% من المنتجات مسعّرة بالريال السعودي!
                string baseUnitName = baseUnitNames[i % baseUnitNames.Length];

                decimal baseSaleYER = priceTiersYER[i % priceTiersYER.Length];
                decimal baseCostYER = Math.Round(baseSaleYER * 0.65m, 2);
                decimal baseSaleInCurr = isSarPriced ? Math.Max(1m, Math.Round(baseSaleYER / 400m, 2)) : baseSaleYER;
                int currId = isSarPriced ? CurrencyConsts.SAR : CurrencyConsts.YER;

                string baseBarcode = $"P{runId}{i:D4}B";
                string? cartonBarcode = null;

                var units = new List<object>
                {
                    new
                    {
                        UnitName = baseUnitName,
                        Barcode = baseBarcode,
                        PiecesPerUnit = 1m,
                        CurrencyId = currId,
                        SalePrice = baseSaleInCurr,
                        InitialCostYER = baseCostYER
                    }
                };

                // 300 منتج تملك أيضاً درزن (12) و كرتون (24) بأسعار جملة مختلفة!
                if (i <= 300)
                {
                    cartonBarcode = $"P{runId}{i:D4}C";
                    units.Add(new
                    {
                        UnitName = "درزن",
                        Barcode = $"P{runId}{i:D4}D",
                        PiecesPerUnit = 12m,
                        CurrencyId = currId,
                        SalePrice = Math.Round(baseSaleInCurr * 12m * 0.95m, 2),
                        InitialCostYER = Math.Round(baseCostYER * 12m, 2)
                    });
                    units.Add(new
                    {
                        UnitName = "كرتون",
                        Barcode = cartonBarcode,
                        PiecesPerUnit = 24m,
                        CurrencyId = currId,
                        SalePrice = Math.Round(baseSaleInCurr * 24m * 0.90m, 2),
                        InitialCostYER = Math.Round(baseCostYER * 24m, 2)
                    });
                }

                var res = await adminClient.PostAsJsonAsync("/api/products", new
                {
                    Name = $"{prefix}Prod_{i:D4}",
                    CategoryId = catId,
                    SupplierId = supplierId,
                    TaxClassId = taxId,
                    MinStockLevel = (decimal)(5 + i % 20),
                    ImagePath = (string?)null,
                    IsReturnable = i % 15 != 0,
                    IsQuickItem = i <= 25,
                    Units = units
                }, ct);

                var body = await res.Content.ReadAsStringAsync(ct);
                if (!res.IsSuccessStatusCode)
                {
                    errors.Add($"Prod #{i}: {res.StatusCode} - {body}");
                    return;
                }

                int prodId = ExtractId(body);
                createdProducts.Add((i, prodId, baseBarcode, cartonBarcode));
            });

        errors.Should().BeEmpty($"حدثت أخطاء أثناء إنشاء الـ 1,000 منتج:\n{string.Join("\n", errors.Take(10))}");
        createdProducts.Should().HaveCount(1000);

        // =========================================================================
        // 4) اختبارات الوحدات والباركود والحماية + التحويل الفعلي بين الوحدات في الشراء والبيع!
        // =========================================================================
        var sampleMultiUnitProd = createdProducts.First(p => p.Index == 1);

        // أ) فحص البحث بالباركود للوحدة الأساسية وللكرتون
        var baseBcRes = await adminClient.GetAsync($"/api/products/barcode/{sampleMultiUnitProd.BaseBarcode}");
        baseBcRes.StatusCode.Should().Be(HttpStatusCode.OK, await baseBcRes.Content.ReadAsStringAsync());

        var cartonBcRes = await adminClient.GetAsync($"/api/products/barcode/{sampleMultiUnitProd.CartonBarcode}");
        cartonBcRes.StatusCode.Should().Be(HttpStatusCode.OK, await cartonBcRes.Content.ReadAsStringAsync());

        // ب) إضافة وحدة رابعة (باكيت = 6 حبات) عبر POST /api/products/{id}/units
        string packBarcode = $"P{runId}0001K";
        var addPackRes = await adminClient.PostAsJsonAsync($"/api/products/{sampleMultiUnitProd.ProductId}/units", new
        {
            UnitName = "باكيت",
            Barcode = packBarcode,
            PiecesPerUnit = 6m,
            CurrencyId = CurrencyConsts.YER,
            SalePrice = 1_150m
        });
        addPackRes.IsSuccessStatusCode.Should().BeTrue(await addPackRes.Content.ReadAsStringAsync());

        // ج) اختبارات سلبية: منع باركود مكرر، ومنع معامل تحويل <= 0، ومنع وحدة أساسية ثانية (PiecesPerUnit = 1)
        (await adminClient.PostAsJsonAsync($"/api/products/{sampleMultiUnitProd.ProductId}/units", new
        {
            UnitName = "مكرر",
            Barcode = packBarcode,
            PiecesPerUnit = 4m,
            CurrencyId = CurrencyConsts.YER,
            SalePrice = 800m
        })).IsSuccessStatusCode.Should().BeFalse("يجب منع تكرار الباركود!");

        (await adminClient.PostAsJsonAsync($"/api/products/{sampleMultiUnitProd.ProductId}/units", new
        {
            UnitName = "خطأ",
            Barcode = $"BAD{runId}1",
            PiecesPerUnit = 0m,
            CurrencyId = CurrencyConsts.YER,
            SalePrice = 500m
        })).IsSuccessStatusCode.Should().BeFalse("يجب منع معامل تحويل <= 0!");

        (await adminClient.PostAsJsonAsync($"/api/products/{sampleMultiUnitProd.ProductId}/units", new
        {
            UnitName = "أساسية ثانية",
            Barcode = $"BAD{runId}2",
            PiecesPerUnit = 1m,
            CurrencyId = CurrencyConsts.YER,
            SalePrice = 500m
        })).IsSuccessStatusCode.Should().BeFalse("يجب منع وجود أكثر من وحدة أساسية واحدة (PiecesPerUnit=1) لنفس المنتج!");

        // د) اختبار معامل التحويل الحقيقي على المخزون:
        //    شراء 2 كرتون (2 × 24 = 48 حبة) -> بيع 1 درزن (12 حبة) + 1 باكيت (6 حبات) + 3 حبات = 21 حبة -> المتبقي بالضبط = 27 حبة!
        int pieceUnitId, packUnitId, dozenUnitId, cartonUnitId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var uList = await db.ProductUnits.AsNoTracking()
                .Where(u => u.ProductId == sampleMultiUnitProd.ProductId && u.IsActive)
                .ToListAsync();
            pieceUnitId = uList.Single(u => u.PiecesPerUnit == 1m).UnitId;
            packUnitId = uList.Single(u => u.PiecesPerUnit == 6m).UnitId;
            dozenUnitId = uList.Single(u => u.PiecesPerUnit == 12m).UnitId;
            cartonUnitId = uList.Single(u => u.PiecesPerUnit == 24m).UnitId;
        }

        // شراء 2 كرتون (48 حبة أساسية)
        var purRes = await adminClient.PostAsJsonAsync("/api/purchases", new
        {
            IdempotencyKey = Guid.NewGuid(),
            InvoiceTypeId = purchaseInvTypeId,
            SupplierId = supplierId,
            LocationId = branchLocationId,
            PeriodId = (int?)null,
            CurrencyId = CurrencyConsts.YER,
            ExchangeRate = 1m,
            SupplierInvoiceNo = $"{prefix}CONV-1",
            Notes = "اختبار تحويل الوحدات في الشراء",
            Items = new[] { new { UnitId = cartonUnitId, Quantity = 2m, BonusQuantity = 0m, UnitPrice = 4_800m, DiscountAmount = 0m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)null } },
            Payments = (object?)null
        });
        purRes.StatusCode.Should().Be(HttpStatusCode.Created, await purRes.Content.ReadAsStringAsync());

        // التأكد أن المخزون أضاف 48 حبة أساسية بالضبط!
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var bal = await db.InventoryBalances.AsNoTracking().FirstAsync(b => b.LocationId == branchLocationId && b.ProductId == sampleMultiUnitProd.ProductId);
            bal.Quantity.Should().Be(48m, "شراء 2 كرتون (×24) يجب أن يضيف 48 حبة بالوحدة الأساسية!");
        }

        // فتح وردية مؤقتة أو استخدام الوردية المفتوحة الحالية لبيع 1 درزن + 1 باكيت + 3 حبات
        int periodId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var existingOpen = await db.Periods.AsNoTracking().FirstOrDefaultAsync(p => p.OpenedByUserId == adminUser.UserId && !p.IsClosed && p.IsActive);
            if (existingOpen != null)
            {
                periodId = existingOpen.PeriodId;
            }
            else
            {
                // التأكد أن الجهاز متاح أو فتح وردية على جهاز جديد
                var freeReg = await db.Registers.AsNoTracking()
                    .FirstOrDefaultAsync(r => r.LocationId == branchLocationId && r.IsActive
                        && !db.Periods.Any(p => p.RegisterId == r.RegisterId && !p.IsClosed && p.IsActive));
                int targetRegId = freeReg?.RegisterId ?? registerId;
                var openRes = await adminClient.PostAsJsonAsync("/api/periods/open", new { RegisterId = targetRegId, Name = $"{prefix}ConvPeriod", OpeningCashYER = 10_000m });
                openRes.IsSuccessStatusCode.Should().BeTrue(await openRes.Content.ReadAsStringAsync());
                periodId = ExtractId(await openRes.Content.ReadAsStringAsync());
            }
        }

        var saleRes = await adminClient.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = periodId,
            CustomerId = (int?)null,
            Notes = "بيع مختلط بالدرزن والباكيت والحبة",
            Details = new[]
            {
                new { UnitId = dozenUnitId, Quantity = 1m }, // 12 حبة
                new { UnitId = packUnitId, Quantity = 1m },  // 6 حبات
                new { UnitId = pieceUnitId, Quantity = 3m }  // 3 حبات
            },
            Payments = new[] { new { MethodId = PaymentMethodConsts.Cash, AccountId = SystemAccountConsts.MainCashAccountId, CurrencyId = CurrencyConsts.YER, Amount = 50_000m, ReferenceNumber = (string?)null, Notes = (string?)null } }
        });
        saleRes.IsSuccessStatusCode.Should().BeTrue(await saleRes.Content.ReadAsStringAsync());

        // التحقق الدقيق: 48 - 12 - 6 - 3 = 27 حبة أساسية بالضبط!
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var bal = await db.InventoryBalances.AsNoTracking().FirstAsync(b => b.LocationId == branchLocationId && b.ProductId == sampleMultiUnitProd.ProductId);
            bal.Quantity.Should().Be(27m, "بيع 1 درزن (12) + 1 باكيت (6) + 3 حبات يجب أن يخصم 21 حبة من 48 ليتبقى 27 بالضبط!");
        }

        // هـ) فحص تعطيل وإعادة تفعيل منتج رصيده صفر (المنتج #999)
        var zeroStockProd = createdProducts.First(p => p.Index == 999);
        (await adminClient.PutAsync($"/api/products/{zeroStockProd.ProductId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await adminClient.PutAsync($"/api/products/{zeroStockProd.ProductId}/reactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);

        sw.Stop();
        _output.WriteLine($"✅ Phase 4 PASSED in {sw.Elapsed.TotalSeconds:F2}s");
        _output.WriteLine($"📂 Categories created: 100 (10 Roots + 90 Leafs) | Non-Leaf guard verified");
        _output.WriteLine($"📦 Products created: 1,000 | Units created: 1,601+ (Piece/Kg/Liter/Pack/Dozen/Carton) | YER & SAR pricing");
        _output.WriteLine($"⚖️ Unit Conversion verified end-to-end: +2 Cartons (48) - 1 Dozen (12) - 1 Pack (6) - 3 Pieces (3) = 27 Base Pieces EXACT!");
    }

    #region Helpers

    private static int ExtractId(string responseBody)
    {
        var data = JsonDocument.Parse(responseBody).RootElement.GetProperty("data");
        if (data.ValueKind == JsonValueKind.Number)
            return data.GetInt32();
        if (data.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in data.EnumerateObject())
                if (prop.Name.EndsWith("Id", StringComparison.OrdinalIgnoreCase) && prop.Value.ValueKind == JsonValueKind.Number)
                    return prop.Value.GetInt32();
        }
        throw new InvalidOperationException($"تعذر استخراج المعرف من الاستجابة: {responseBody}");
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