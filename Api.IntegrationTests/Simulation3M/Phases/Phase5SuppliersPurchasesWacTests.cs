using Api.IntegrationTests.Simulation3M.Infrastructure;
using Application.Interfaces.Models;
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
[Trait("Phase", "Phase5")]
public class Phase5SuppliersPurchasesWacTests : IClassFixture<SimulationWebApplicationFactory>
{
    private readonly SimulationWebApplicationFactory _factory;
    private readonly ITestOutputHelper _output;

    public Phase5SuppliersPurchasesWacTests(
        SimulationWebApplicationFactory factory,
        ITestOutputHelper output)
    {
        _factory = factory;
        _output = output;
    }

    // يفحص Phase 5 بالكامل عبر الـ API الحقيقي على SuperMarketDB_Tests:
    // 100 مورد متعدد العملات (YER/SAR/USD) + أرصدة افتتاحية + 1,000 فاتورة شراء عبر 3 أشهر بأسعار صرف متغيرة +
    // حاسبة IAS 2 WAC مستقلة + مرتجعات وإلغاءات وحماية ضد الإلغاء المزدوج + مطابقة View_SupplierFullDetails
    [Fact]
    public async Task Phase5_100Suppliers_1000PurchasesAcross3Months_IndependentWacAndReconciliation_ShouldPass()
    {
        var sw = Stopwatch.StartNew();
        string runId = DateTime.UtcNow.ToString("HHmmss");
        string prefix = $"SIM3M_P5_{runId}_";
        var latency = new LatencyStats();

        // ضبط الساعة الوهمية لبداية الشهر الأول
        _factory.Clock.SetLocalTime(new DateTime(2026, 1, 2, 9, 0, 0));

        // 1) تجهيز المراجع + حساب بنكي ممول بسخاء + مخزنين + 30 منتجاً + منتج WAC المرجعي
        User adminUser;
        List<string> allPerms;
        int loc1Id, loc2Id, leafCatId, zeroTaxClassId, invTypeId, purRetReasonId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            adminUser = await db.Users.AsNoTracking().FirstAsync(u => u.IsActive);
            allPerms = await db.Permissions.AsNoTracking().Where(p => p.IsActive).Select(p => p.PermissionCode).ToListAsync();

            var locs = await db.Locations.Where(l => l.IsActive).OrderBy(l => l.LocationId).Take(2).ToListAsync();
            if (locs.Count < 2)
            {
                var wh = new Location
                {
                    LocationName = $"{prefix}Warehouse",
                    LocationType = LocationTypes.Warehouse,
                    IsActive = true,
                    CreatedAt = _factory.Clock.Now,
                    CreatedBy = adminUser.UserId,
                    LastModified = _factory.Clock.Now,
                    UserModified = adminUser.UserId
                };
                db.Locations.Add(wh);
                await db.SaveChangesAsync();
                locs.Add(wh);
            }
            loc1Id = locs[0].LocationId;
            loc2Id = locs[1].LocationId;

            // اختيار قسم نهائي (Leaf) لربط منتجات الاختبار
            var parentIds = await db.Categories.Where(c => c.ParentCategoryId.HasValue).Select(c => c.ParentCategoryId!.Value).Distinct().ToListAsync();
            var leafCat = await db.Categories.AsNoTracking().FirstAsync(c => c.IsActive && !parentIds.Contains(c.CategoryId));
            leafCatId = leafCat.CategoryId;

            zeroTaxClassId = (await db.TaxClasses.AsNoTracking().FirstOrDefaultAsync(t => t.IsActive && t.CalculationType == TaxCalculationTypes.Exempt)
                ?? await db.TaxClasses.AsNoTracking().FirstAsync(t => t.IsActive)).TaxClassId;

            invTypeId = (await db.PurchaseInvoiceTypes.AsNoTracking().FirstAsync(t => t.IsActive)).InvoiceTypeId;
            purRetReasonId = (await db.InventoryReasons.AsNoTracking().FirstAsync(r => r.IsActive && r.IsPurchaseReturnAllowed)).ReasonTypeId;
        }

        using var adminClient = CreateAdminClient(adminUser, allPerms);

        async Task<int> CreateAndFundBankAsync(string suffix, int currId, decimal amount, decimal rate)
        {
            var bRes = await adminClient.PostAsJsonAsync("/api/financialaccounts", new
            {
                AccountName = $"{prefix}Bank_{suffix}",
                AccountTypeId = AccountTypeConsts.Bank,
                BaseCurrencyId = currId
            });
            bRes.IsSuccessStatusCode.Should().BeTrue(await bRes.Content.ReadAsStringAsync());
            int bId = ExtractId(await bRes.Content.ReadAsStringAsync());

            var fRes = await adminClient.PostAsJsonAsync("/api/cashtransactions/capital", new
            {
                AccountId = bId,
                MethodId = PaymentMethodConsts.BankTransfer,
                CurrencyId = currId,
                OriginalAmount = amount,
                ExchangeRate = rate,
                IsDeposit = true,
                PeriodId = (int?)null,
                ReferenceNumber = $"{prefix}FUND_{suffix}",
                Notes = $"تمويل بنك {suffix}"
            });
            fRes.StatusCode.Should().Be(HttpStatusCode.Created, await fRes.Content.ReadAsStringAsync());
            return bId;
        }

        int bankYerId = await CreateAndFundBankAsync("YER", CurrencyConsts.YER, 500_000_000m, 1m);
        int bankSarId = await CreateAndFundBankAsync("SAR", CurrencyConsts.SAR, 1_500_000m, 400m);
        int bankUsdId = await CreateAndFundBankAsync("USD", CurrencyConsts.USD, 500_000m, 1_500m);
        // =========================================================================
        // 2) إنشاء 100 مورد متعدد العملات (60 YER + 30 SAR + 10 USD) + أرصدة افتتاحية لـ 40 مورداً
        // =========================================================================
        var suppliers = new ConcurrentBag<(int Index, int SupplierId, int CurrencyId)>();

        await Parallel.ForEachAsync(
            Enumerable.Range(1, 100),
            new ParallelOptions { MaxDegreeOfParallelism = 6 },
            async (i, ct) =>
            {
                int currId = i <= 60 ? CurrencyConsts.YER : i <= 90 ? CurrencyConsts.SAR : CurrencyConsts.USD;
                var res = await adminClient.PostAsJsonAsync("/api/suppliers", new
                {
                    Name = $"{prefix}Supp_{i:D3}",
                    Phone = SimPhoneGenerator.NextPhone(),
                    Notes = $"مورد محاكاة عملة {currId}",
                    DefaultCurrencyId = currId
                }, ct);
                var body = await res.Content.ReadAsStringAsync(ct);
                res.IsSuccessStatusCode.Should().BeTrue($"فشل إنشاء المورد #{i}: {body}");
                int suppId = ExtractId(body);
                suppliers.Add((i, suppId, currId));

                // رصيد افتتاحي لأول 40 مورداً عبر API الرسمي
                if (i <= 40)
                {
                    decimal obAmount = currId == CurrencyConsts.YER ? 25_000m : currId == CurrencyConsts.SAR ? 100m : 50m;
                    var obRes = await adminClient.PostAsJsonAsync($"/api/suppliers/{suppId}/opening-balances", new
                    {
                        CurrencyId = currId,
                        Amount = obAmount
                    }, ct);
                    obRes.IsSuccessStatusCode.Should().BeTrue(await obRes.Content.ReadAsStringAsync(ct));
                }
            });

        var suppList = suppliers.OrderBy(s => s.Index).ToList();
        suppList.Should().HaveCount(100);

        // =========================================================================
        // 3) إنشاء 30 منتجاً للتوريد الكثيف + منتج مخصص 100% للتحقق الرياضي المستقل من IAS 2 WAC
        // =========================================================================
        var bulkUnits = new List<(int ProductId, int PieceUnitId, int? CartonUnitId)>();
        for (int p = 1; p <= 31; p++)
        {
            var units = new List<object>
            {
                new { UnitName = "حبة", Barcode = $"P5{runId}{p:D3}B", PiecesPerUnit = 1m, CurrencyId = CurrencyConsts.YER, SalePrice = 1_500m, InitialCostYER = 500m }
            };
            if (p <= 12 || p == 31)
            {
                units.Add(new { UnitName = "كرتون", Barcode = $"P5{runId}{p:D3}C", PiecesPerUnit = 24m, CurrencyId = CurrencyConsts.YER, SalePrice = 32_000m, InitialCostYER = 12_000m });
            }

            var pRes = await adminClient.PostAsJsonAsync("/api/products", new
            {
                Name = p == 31 ? $"{prefix}WAC_Exact_Prod" : $"{prefix}Prod_{p:D2}",
                CategoryId = leafCatId,
                suppList[0].SupplierId,
                TaxClassId = zeroTaxClassId,
                MinStockLevel = 5m,
                ImagePath = (string?)null,
                IsReturnable = true,
                IsQuickItem = false,
                Units = units
            });
            pRes.IsSuccessStatusCode.Should().BeTrue(await pRes.Content.ReadAsStringAsync());
            int prodId = ExtractId(await pRes.Content.ReadAsStringAsync());

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var dbUnits = await db.ProductUnits.AsNoTracking().Where(u => u.ProductId == prodId && u.IsActive).ToListAsync();
            int baseUid = dbUnits.Single(u => u.PiecesPerUnit == 1m).UnitId;
            int? cartonUid = dbUnits.FirstOrDefault(u => u.PiecesPerUnit == 24m)?.UnitId;
            bulkUnits.Add((prodId, baseUid, cartonUid));
        }

        var wacProd = bulkUnits[30]; // المنتج #31 المعزول تماماً لاختبار حاسبة WAC المستقلة!
        var poolUnits = bulkUnits.Take(30).ToList();

        // =========================================================================
        // 4) اختبار حاسبة IAS 2 WAC المستقلة خطوة بخطوة (شراء منخفض -> مرتفع -> كرتون+بونص -> SAR -> مرتجع -> إلغاء + منع Double Cancel)
        // =========================================================================
        var yerSupp = suppList.First(s => s.CurrencyId == CurrencyConsts.YER);
        var sarSupp = suppList.First(s => s.CurrencyId == CurrencyConsts.SAR);

        async Task<decimal> GetCurrentWacAsync(int baseUnitId)
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            return (await db.ProductPriceHistories.AsNoTracking()
                .FirstAsync(ph => ph.UnitId == baseUnitId && ph.IsCurrent && ph.IsActive == true)).EffectiveCost;
        }

        // خطوة WAC 1: شراء 10 حبات × 500 ريال = 5,000 (المخزون السابق 0 -> WAC = 500.0000)
        var wacPur1 = await adminClient.PostAsJsonAsync("/api/purchases", new
        {
            IdempotencyKey = Guid.NewGuid(),
            InvoiceTypeId = invTypeId,
            yerSupp.SupplierId,
            LocationId = loc1Id,
            PeriodId = (int?)null,
            CurrencyId = CurrencyConsts.YER,
            ExchangeRate = 1m,
            SupplierInvoiceNo = $"{prefix}W1",
            Notes = "WAC 1 - منخفض",
            Items = new[] { new { UnitId = wacProd.PieceUnitId, Quantity = 10m, BonusQuantity = 0m, UnitPrice = 500m, DiscountAmount = 0m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)null } },
            Payments = (object?)null
        });
        wacPur1.StatusCode.Should().Be(HttpStatusCode.Created, await wacPur1.Content.ReadAsStringAsync());
        decimal refQty = 10m;
        decimal refWac = Math.Round(5_000m / 10m, 4); // 500.0000
        (await GetCurrentWacAsync(wacProd.PieceUnitId)).Should().Be(refWac);

        // خطوة WAC 2: شراء 20 حبة × 800 ريال = 16,000 -> WAC = (10*500 + 16,000) / 30 = 700.0000
        var wacPur2 = await adminClient.PostAsJsonAsync("/api/purchases", new
        {
            IdempotencyKey = Guid.NewGuid(),
            InvoiceTypeId = invTypeId,
            yerSupp.SupplierId,
            LocationId = loc2Id,
            PeriodId = (int?)null,
            CurrencyId = CurrencyConsts.YER,
            ExchangeRate = 1m, // موقع ثانٍ -> WAC يحسب عبر كل المواقع!
            SupplierInvoiceNo = $"{prefix}W2",
            Notes = "WAC 2 - مرتفع في موقع 2",
            Items = new[] { new { UnitId = wacProd.PieceUnitId, Quantity = 20m, BonusQuantity = 0m, UnitPrice = 800m, DiscountAmount = 0m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)null } },
            Payments = (object?)null
        });
        wacPur2.StatusCode.Should().Be(HttpStatusCode.Created, await wacPur2.Content.ReadAsStringAsync());
        refWac = Math.Round((refQty * refWac + 16_000m) / (refQty + 20m), 4); // 700.0000
        refQty += 20m; // 30
        (await GetCurrentWacAsync(wacProd.PieceUnitId)).Should().Be(refWac);

        // خطوة WAC 3: شراء 1 كرتون (24 حبة) + 1 كرتون بونص (24 حبة) = 48 حبة بسعر 14,400 ريال -> WAC = (30*700 + 14,400) / 78 = 453.8462
        var wacPur3 = await adminClient.PostAsJsonAsync("/api/purchases", new
        {
            IdempotencyKey = Guid.NewGuid(),
            InvoiceTypeId = invTypeId,
            yerSupp.SupplierId,
            LocationId = loc1Id,
            PeriodId = (int?)null,
            CurrencyId = CurrencyConsts.YER,
            ExchangeRate = 1m,
            SupplierInvoiceNo = $"{prefix}W3",
            Notes = "WAC 3 - كرتون مع بونص",
            Items = new[] { new { UnitId = wacProd.CartonUnitId!.Value, Quantity = 1m, BonusQuantity = 1m, UnitPrice = 14_400m, DiscountAmount = 0m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)null } },
            Payments = (object?)null
        });
        wacPur3.StatusCode.Should().Be(HttpStatusCode.Created, await wacPur3.Content.ReadAsStringAsync());
        refWac = Math.Round((refQty * refWac + 14_400m) / (refQty + 48m), 4); // 453.8462
        refQty += 48m; // 78
        (await GetCurrentWacAsync(wacProd.PieceUnitId)).Should().Be(refWac);

        // خطوة WAC 4: شراء 10 حبات بالريال السعودي (2 SAR × 420 = 8,400 YER) -> WAC = (78*453.8462 + 8,400) / 88 = 497.7273
        var wacPur4 = await adminClient.PostAsJsonAsync("/api/purchases", new
        {
            IdempotencyKey = Guid.NewGuid(),
            InvoiceTypeId = invTypeId,
            sarSupp.SupplierId,
            LocationId = loc1Id,
            PeriodId = (int?)null,
            CurrencyId = CurrencyConsts.SAR,
            ExchangeRate = 420m,
            SupplierInvoiceNo = $"{prefix}W4-SAR",
            Notes = "WAC 4 - سعودي",
            Items = new[] { new { UnitId = wacProd.PieceUnitId, Quantity = 10m, BonusQuantity = 0m, UnitPrice = 2m, DiscountAmount = 0m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)null } },
            Payments = (object?)null
        });
        wacPur4.StatusCode.Should().Be(HttpStatusCode.Created, await wacPur4.Content.ReadAsStringAsync());
        string wacPur4No = JsonDocument.Parse(await wacPur4.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;
        decimal wacBeforePur4 = refWac;
        refWac = Math.Round((refQty * refWac + 8_400m) / (refQty + 10m), 4); // 497.7273
        refQty += 10m; // 88
        (await GetCurrentWacAsync(wacProd.PieceUnitId)).Should().Be(refWac);

        // خطوة WAC 5: إلغاء فاتورة الشراء 4 -> يجب عكس الـ WAC وعودته بالضبط إلى wacBeforePur4، ومنع الإلغاء المزدوج (409)!
        int wacPur4Id;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            wacPur4Id = (await db.PurchaseInvoices.AsNoTracking().FirstAsync(i => i.InvoiceNumber == wacPur4No)).InvoiceId;
        }

        (await adminClient.PutAsJsonAsync($"/api/purchases/{wacPur4Id}/cancel", new { Reason = "اختبار عكس WAC" }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await adminClient.PutAsJsonAsync($"/api/purchases/{wacPur4Id}/cancel", new { Reason = "محاولة إلغاء مزدوج" }))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);

        decimal expectedWacAfterCancel = Math.Round((refQty * refWac - 8_400m) / (refQty - 10m), 4);
        (await GetCurrentWacAsync(wacProd.PieceUnitId)).Should().BeApproximately(expectedWacAfterCancel, 0.0005m);
        (await GetCurrentWacAsync(wacProd.PieceUnitId)).Should().BeApproximately(wacBeforePur4, 0.0005m);

        // خطوة حماية: منع إلغاء فاتورة شراء بعد عمل مرتجع مشتريات عليها (409 Conflict)
        int wacPur2Id, wacPur2DetailId;
        string wacPur2No = JsonDocument.Parse(await wacPur2.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var inv2 = await db.PurchaseInvoices.Include(i => i.PurchaseInvoiceDetails).AsNoTracking().FirstAsync(i => i.InvoiceNumber == wacPur2No);
            wacPur2Id = inv2.InvoiceId;
            wacPur2DetailId = inv2.PurchaseInvoiceDetails.First().DetailId;
        }

        var pretRes = await adminClient.PostAsJsonAsync("/api/purchases/returns", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PurchaseInvoiceId = wacPur2Id,
            LocationId = loc2Id,
            PeriodId = (int?)null,
            CashRefundAccountId = (int?)null,
            CashRefundMethodId = (int?)null,
            CashRefundReferenceNumber = (string?)null,
            Notes = "مرتجع مشتريات جزئي",
            Items = new[] { new { DetailId = wacPur2DetailId, ReasonTypeId = purRetReasonId, QuantityReturned = 5m } }
        });
        pretRes.StatusCode.Should().Be(HttpStatusCode.Created, await pretRes.Content.ReadAsStringAsync());

        (await adminClient.PutAsJsonAsync($"/api/purchases/{wacPur2Id}/cancel", new { Reason = "يجب رفضه لوجود مرتجع" }))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);

        // =========================================================================
        // 5) ضخ 1,000 فاتورة شراء حقيقية عبر 3 أشهر (يناير / فبراير / مارس) بأسعار صرف متغيرة!
        // =========================================================================
        // الشهر 1 (يناير): 350 فاتورة (SAR=400, USD=1500)
        // الشهر 2 (فبراير): 350 فاتورة (SAR=420, USD=1600)
        // الشهر 3 (مارس): 300 فاتورة (SAR=390, USD=1450)
        var monthSpecs = new[]
        {
            (Month: 1, StartDate: new DateTime(2026, 1, 5, 10, 0, 0), Count: 350, SarRate: 400m, UsdRate: 1500m),
            (Month: 2, StartDate: new DateTime(2026, 2, 5, 10, 0, 0), Count: 350, SarRate: 420m, UsdRate: 1600m),
            (Month: 3, StartDate: new DateTime(2026, 3, 5, 10, 0, 0), Count: 300, SarRate: 390m, UsdRate: 1450m)
        };

        var purchaseErrors = new ConcurrentBag<string>();
        int globalSeq = 0;
        var month1SampleInvoiceNos = new ConcurrentBag<(string InvoiceNo, decimal ExpectedRate)>();

        foreach (var ms in monthSpecs)
        {
            _factory.Clock.SetLocalTime(ms.StartDate);
            int startSeq = globalSeq;
            globalSeq += ms.Count;

            await Parallel.ForEachAsync(
                Enumerable.Range(startSeq + 1, ms.Count),
                new ParallelOptions { MaxDegreeOfParallelism = 6 },
                async (seq, ct) =>
                {
                    var supp = suppList[(seq - 1) % suppList.Count];
                    var unitEntry = poolUnits[(seq - 1) % poolUnits.Count];
                    bool useCarton = unitEntry.CartonUnitId.HasValue && seq % 3 == 0;
                    int targetUnitId = useCarton ? unitEntry.CartonUnitId!.Value : unitEntry.PieceUnitId;
                    int targetLocId = seq % 2 == 0 ? loc1Id : loc2Id;

                    decimal rate = supp.CurrencyId == CurrencyConsts.YER ? 1m
                        : supp.CurrencyId == CurrencyConsts.SAR ? ms.SarRate : ms.UsdRate;

                    decimal unitPriceYER = useCarton ? 10_000m + seq % 5 * 500m : 450m + seq % 7 * 50m;
                    decimal unitPriceInCurr = supp.CurrencyId == CurrencyConsts.YER
                        ? unitPriceYER
                        : Math.Max(1m, Math.Round(unitPriceYER / rate, 2));

                    decimal qty = useCarton ? 2m : 10m + seq % 10;
                    decimal bonus = seq % 5 == 0 ? 1m : 0m;
                    decimal lineTotal = MoneyCalculator.RoundDecimal(qty * unitPriceInCurr);

                    int targetBankId = supp.CurrencyId == CurrencyConsts.YER ? bankYerId
                          : (supp.CurrencyId == CurrencyConsts.SAR ? bankSarId : bankUsdId);

                    object[]? payments = (seq % 3) switch
                    {
                        0 => new object[] { new { MethodId = PaymentMethodConsts.BankTransfer, AccountId = targetBankId, Amount = lineTotal, ReferenceNumber = $"P5M{ms.Month}-{seq}-{Guid.NewGuid():N}"[..20] } },
                        1 => new object[] { new { MethodId = PaymentMethodConsts.BankTransfer, AccountId = targetBankId, Amount = MoneyCalculator.RoundDecimal(lineTotal * 0.4m), ReferenceNumber = $"P5M{ms.Month}-{seq}-{Guid.NewGuid():N}"[..20] } },
                        _ => null
                    };

                    var reqSw = Stopwatch.StartNew();
                    var res = await adminClient.PostAsJsonAsync("/api/purchases", new
                    {
                        IdempotencyKey = Guid.NewGuid(),
                        InvoiceTypeId = invTypeId,
                        supp.SupplierId,
                        LocationId = targetLocId,
                        PeriodId = (int?)null,
                        supp.CurrencyId,
                        ExchangeRate = rate,
                        SupplierInvoiceNo = $"SINV-{ms.Month}-{seq:D4}",
                        Notes = $"مشتريات شهر {ms.Month} #{seq}",
                        Items = new[]
                        {
                            new
                            {
                                UnitId = targetUnitId,
                                Quantity = qty,
                                BonusQuantity = bonus,
                                UnitPrice = unitPriceInCurr,
                                DiscountAmount = 0m,
                                TaxPercentage = 0m,
                                ExpiryDate = seq % 4 == 0 ? (DateOnly?)DateOnly.FromDateTime(ms.StartDate.AddDays(90)) : null
                            }
                        },
                        Payments = payments
                    }, ct);
                    reqSw.Stop();
                    latency.Record(reqSw.Elapsed.TotalMilliseconds);

                    var body = await res.Content.ReadAsStringAsync(ct);
                    if (res.StatusCode != HttpStatusCode.Created)
                    {
                        purchaseErrors.Add($"Pur #{seq} (M{ms.Month}): {res.StatusCode} - {body}");
                        return;
                    }

                    if (ms.Month == 1 && supp.CurrencyId != CurrencyConsts.YER && month1SampleInvoiceNos.Count < 10)
                    {
                        string invNo = JsonDocument.Parse(body).RootElement.GetProperty("data").GetString()!;
                        month1SampleInvoiceNos.Add((invNo, rate));
                    }
                });
        }

        purchaseErrors.Should().BeEmpty($"حدثت أخطاء في الـ 1,000 فاتورة شراء:\n{string.Join("\n", purchaseErrors.Take(10))}");
        latency.Count.Should().Be(1000);

        // =========================================================================
        // 6) التحقق الختامي: ثبات أسعار الصرف التاريخية للشهر 1 + مطابقة أرصدة كل الـ 100 مورد مع SQL Views!
        // =========================================================================
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // أ) فواتير الشهر 1 بالعملات الأجنبية حافظت على سعر الصرف التاريخي (400 للـ SAR و 1500 للـ USD) رغم تغيره في الشهر 2 و 3!
            foreach (var sample in month1SampleInvoiceNos)
            {
                var dbInv = await db.PurchaseInvoices.AsNoTracking().FirstAsync(i => i.InvoiceNumber == sample.InvoiceNo);
                dbInv.ExchangeRate.Should().Be(sample.ExpectedRate, "يجب ألا تتغير أسعار الصرف التاريخية للفواتير السابقة!");
            }

            // ب) مطابقة أرصدة كل الموردين الـ 100 مع View_SupplierFullDetails و View_SupplierOutstandingInvoices
            var mySuppIds = suppList.Select(s => s.SupplierId).ToList();
            var fullViews = await db.ViewSupplierFullDetails.AsNoTracking()
                .Where(v => mySuppIds.Contains(v.SupplierID))
                .ToListAsync();

            var outstandingGrouped = (await db.ViewSupplierOutstandingInvoices.AsNoTracking()
                .Where(i => mySuppIds.Contains(i.SupplierID))
                .GroupBy(i => new { i.SupplierID, i.CurrencyID })
                .Select(g => new { g.Key.SupplierID, g.Key.CurrencyID, SumDebt = g.Sum(x => x.RemainingDebtAmount) })
                .ToListAsync())
                .ToDictionary(x => (x.SupplierID, x.CurrencyID), x => MoneyCalculator.RoundDecimal(x.SumDebt));

            foreach (var sv in fullViews)
            {
                outstandingGrouped.TryGetValue((sv.SupplierID, sv.CurrencyID), out decimal outSum);
                decimal expectedNet = MoneyCalculator.RoundDecimal(sv.RemainingOpeningBalance + outSum);
                sv.NetBalance.Should().Be(expectedNet,
                    $"تعارض في رصيد المورد {sv.SupplierID} ({sv.CurrencyCode}): View={sv.NetBalance} != Expected={expectedNet}");
            }
        }

        sw.Stop();
        var (avg, p50, p95, p99, max) = latency.Compute();
        _output.WriteLine($"✅ Phase 5 PASSED in {sw.Elapsed.TotalSeconds:F2}s");
        _output.WriteLine($"🚚 Suppliers: 100 (60 YER / 30 SAR / 10 USD) | Opening Balances: 40");
        _output.WriteLine($"📦 Purchase Invoices: 1,000/1,000 succeeded across 3 Months (0 errors!)");
        _output.WriteLine($"⏱️ Purchase Latency: Avg={avg}ms | P50={p50}ms | P95={p95}ms | P99={p99}ms | Max={max}ms");
        _output.WriteLine($"🧮 Independent IAS 2 WAC (Low/High/Carton+Bonus/SAR/Cancel Reversal): 100% EXACT MATCH!");
        _output.WriteLine($"⚖️ All 100 Supplier Balances reconciled 100% with SQL Views!");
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