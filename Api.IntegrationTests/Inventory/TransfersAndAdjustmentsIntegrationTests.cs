using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.IntegrationTests.Infrastructure;
using Domain.Entities;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Api.IntegrationTests.Inventory;

public class TransfersAndAdjustmentsIntegrationTests : IntegrationTestBase
{
    public TransfersAndAdjustmentsIntegrationTests(CustomWebApplicationFactory factory) : base(factory) { }

    // 1. رحلة التحويل المخزني الكاملة: إنشاء تحويل (Sequence TRF-) + Idempotency + GET + إلغاء التحويل وعكس الأرصدة بين الموقعين
    [Fact]
    public async Task TransferOrder_CreateIdempotencyGetAndCancel_ShouldSyncBothLocationBalancesAndLogs()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var locations = await db.Locations.Where(l => l.IsActive).Take(2).ToListAsync();

            if (locations.Count < 2)
            {
                var loc2 = new Location
                {
                    LocationName = $"فرع اختبار {Guid.NewGuid():N}"[..20],
                    LocationType = locations[0].LocationType, // 👈 أضف هذا السطر فقط
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = user.UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = user.UserId
                };
                db.Locations.Add(loc2);
                await db.SaveChangesAsync();
                locations.Add(loc2);
            }

            var unit = await db.ProductUnits.Include(u => u.Product).FirstAsync(u => u.IsActive && u.Product.IsActive);
            decimal initialStock = Math.Round(20m * unit.PiecesPerUnit, 3);

            db.InventoryBalances.Add(new InventoryBalance
            {
                LocationId = locations[0].LocationId,
                ProductId = unit.ProductId,
                Quantity = initialStock,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            });

            await db.SaveChangesAsync();
            return new
            {
                user.UserId,
                user.Username,
                FromLocId = locations[0].LocationId,
                ToLocId = locations[1].LocationId,
                unit.UnitId,
                unit.ProductId,
                unit.PiecesPerUnit,
                InitialStock = initialStock
            };
        });

        AuthenticateAs(seed.UserId, seed.Username, "CREATE_TRANSFER_ORDER", "CANCEL_TRANSFER_ORDER", "VIEW_TRANSFER_ORDER_DETAILS");

        // 1) إنشاء إذن تحويل (كمية 3 وحدات)
        var transferKey = Guid.NewGuid();
        var payload = new
        {
            IdempotencyKey = transferKey,
            FromLocationId = seed.FromLocId,
            ToLocationId = seed.ToLocId,
            Notes = "تحويل اختباري",
            Items = new[] { new { UnitId = seed.UnitId, Quantity = 3m } }
        };

        var createRes = await Client.PostAsJsonAsync("/api/transferorders", payload);
        var createBody = await createRes.Content.ReadAsStringAsync();
        createRes.StatusCode.Should().Be(HttpStatusCode.Created, $"فشل التحويل: {createBody}");
        string transferNo = JsonDocument.Parse(createBody).RootElement.GetProperty("data").GetString()!;
        transferNo.Should().StartWith("TRF-");

        // 2) إعادة الإرسال بنفس IdempotencyKey -> نفس الرقم دون تكرار الخصم
        var dupRes = await Client.PostAsJsonAsync("/api/transferorders", payload);
        dupRes.IsSuccessStatusCode.Should().BeTrue();
        JsonDocument.Parse(await dupRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString().Should().Be(transferNo);

        // 3) التحقق من مسار GET ومن الأرصدة في كلا الموقعين في SQL Server
        (await Client.GetAsync($"/api/transferorders/by-number/{transferNo}")).StatusCode.Should().Be(HttpStatusCode.OK);

        decimal movedBaseQty = Math.Round(3m * seed.PiecesPerUnit, 3);
        int transferId = await ExecuteDbContextAsync(async db =>
        {
            var transfer = await db.TransferOrders.FirstAsync(t => t.TransferNumber == transferNo);
            var fromBal = await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.FromLocId && b.ProductId == seed.ProductId);
            var toBal = await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.ToLocId && b.ProductId == seed.ProductId);

            fromBal.Quantity.Should().Be(Math.Round(seed.InitialStock - movedBaseQty, 3));
            toBal.Quantity.Should().Be(movedBaseQty);
            (await db.InventoryLogs.CountAsync(l => l.TransferId == transfer.TransferId)).Should().Be(2); // OUT + IN
            return transfer.TransferId;
        });

        // 4) إلغاء إذن التحويل -> تعود الأرصدة كما كانت تماماً
        var cancelRes = await Client.PutAsJsonAsync($"/api/transferorders/{transferId}/cancel", new { Reason = "تحويل خاطئ" });
        cancelRes.StatusCode.Should().Be(HttpStatusCode.OK, await cancelRes.Content.ReadAsStringAsync());

        await ExecuteDbContextAsync(async db =>
        {
            var fromBal = await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.FromLocId && b.ProductId == seed.ProductId);
            var toBal = await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.ToLocId && b.ProductId == seed.ProductId);
            fromBal.Quantity.Should().Be(seed.InitialStock);
            toBal.Quantity.Should().Be(0m);
        });
    }

    // 2. التسوية الجردية: زيادة (+) -> منع الخصم السالب (400) -> خصم مسموح (-) -> فحص استعلامات Balances و Valuation و Logs
    [Fact]
    public async Task InventoryAdjustment_And_Queries_ShouldEnforceNonNegativeStockAndReturnValuation()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var location = await db.Locations.FirstAsync(l => l.IsActive);
            var unit = await db.ProductUnits.Include(u => u.Product).FirstAsync(u => u.IsActive && u.Product.IsActive);
            var adjReason = await db.InventoryReasons.FirstAsync(r => r.IsActive && r.IsAdjustmentAllowed);
            return new { user.UserId, user.Username, location.LocationId, unit.UnitId, unit.ProductId, unit.PiecesPerUnit, adjReason.ReasonTypeId };
        });

        AuthenticateAs(seed.UserId, seed.Username,
            "ADJUST_INVENTORY_STOCK", "VIEW_INVENTORY_BALANCES", "VIEW_INVENTORY_VALUATION", "VIEW_INVENTORY_LOGS");

        // 1) زيادة جردية +5 وحدات
        var addRes = await Client.PostAsJsonAsync("/api/inventory/adjust", new
        {
            LocationId = seed.LocationId,
            UnitId = seed.UnitId,
            QuantityChange = 5m,
            ReasonTypeId = seed.ReasonTypeId,
            Notes = "جرد افتتاحي موجب"
        });
        addRes.StatusCode.Should().Be(HttpStatusCode.OK, await addRes.Content.ReadAsStringAsync());

        // 2) محاولة خصم -8 وحدات (أكبر من 5) -> مرفوضة 400 BadRequest
        var negRes = await Client.PostAsJsonAsync("/api/inventory/adjust", new
        {
            LocationId = seed.LocationId,
            UnitId = seed.UnitId,
            QuantityChange = -8m,
            ReasonTypeId = seed.ReasonTypeId,
            Notes = "محاولة خصم بالسالب"
        });
        negRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 3) خصم -2 وحدات (مسموح) -> يتبقى 3 وحدات
        var subRes = await Client.PostAsJsonAsync("/api/inventory/adjust", new
        {
            LocationId = seed.LocationId,
            UnitId = seed.UnitId,
            QuantityChange = -2m,
            ReasonTypeId = seed.ReasonTypeId,
            Notes = "إتلاف وحدتين"
        });
        subRes.StatusCode.Should().Be(HttpStatusCode.OK, await subRes.Content.ReadAsStringAsync());

        await ExecuteDbContextAsync(async db =>
        {
            var bal = await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocationId && b.ProductId == seed.ProductId);
            bal.Quantity.Should().Be(Math.Round(3m * seed.PiecesPerUnit, 3));
        });

        // 4) التحقق من عمل استعلامات المخزون والتقييم والسجلات على SQL Views الحقيقية
        (await Client.GetAsync("/api/inventory/balances")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.GetAsync("/api/inventory/valuation")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.GetAsync("/api/inventory/logs")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // 3. الأمان (401/403) + فشل التحويل المتعدد بالكامل (Rollback) + التحويل المتسلسل (A -> B -> C -> A) + منع الإلغاء بعد استهلاك الرصيد (409) + ثبات مجموع المخزون
    [Fact]
    public async Task TransferOrder_Security_Rollback_ChainedABC_And_BlockCancelAfterConsumption_ShouldWorkEndToEnd()
    {
        // 1) فحص الأمان 401 و 403
        ClearAuth();
        (await Client.PostAsJsonAsync("/api/transferorders", new { })).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        AuthenticateAs(1, "viewer", "VIEW_ALL_TRANSFER_ORDERS");
        var forbiddenRes = await Client.PostAsJsonAsync("/api/transferorders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            FromLocationId = 1,
            ToLocationId = 2,
            Notes = "ممنوع",
            Items = new[] { new { UnitId = 1, Quantity = 1m } }
        });
        forbiddenRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // 2) تجهيز 3 مواقع نشطة (A, B, C) ومنتجين بوحدتين أساسيتين (PiecesPerUnit = 1)
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var taxClass = await db.TaxClasses.FirstAsync(t => t.IsActive);
            var category = await db.Categories.FirstAsync(c => c.IsActive);
            var locations = await db.Locations.Where(l => l.IsActive).Take(3).ToListAsync();

            while (locations.Count < 3)
            {
                var newLoc = new Location
                {
                    LocationName = $"فرع سلسلة {locations.Count + 1}-{Guid.NewGuid():N}"[..20],
                    LocationType = locations[0].LocationType,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = user.UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = user.UserId
                };
                db.Locations.Add(newLoc);
                await db.SaveChangesAsync();
                locations.Add(newLoc);
            }

            var prod1 = new Product { Name = $"أرز سلسلة {Guid.NewGuid():N}"[..25], CategoryId = category.CategoryId, TaxClassId = taxClass.TaxClassId, MinStockLevel = 5m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            var prod2 = new Product { Name = $"سكر سلسلة {Guid.NewGuid():N}"[..25], CategoryId = category.CategoryId, TaxClassId = taxClass.TaxClassId, MinStockLevel = 5m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.Products.AddRange(prod1, prod2);
            await db.SaveChangesAsync();

            var unit1 = new ProductUnit { ProductId = prod1.ProductId, UnitName = "حبة", Barcode = $"T1-{Guid.NewGuid():N}"[..16], PiecesPerUnit = 1m, CurrencyId = 1, SalePrice = 100m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            var unit2 = new ProductUnit { ProductId = prod2.ProductId, UnitName = "حبة", Barcode = $"T2-{Guid.NewGuid():N}"[..16], PiecesPerUnit = 1m, CurrencyId = 1, SalePrice = 100m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.ProductUnits.AddRange(unit1, unit2);

            // رصيد الفرع A: منتج 1 = 100 حبة، منتج 2 = 5 حبات فقط
            db.InventoryBalances.AddRange(
                new InventoryBalance { LocationId = locations[0].LocationId, ProductId = prod1.ProductId, Quantity = 100m, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId },
                new InventoryBalance { LocationId = locations[0].LocationId, ProductId = prod2.ProductId, Quantity = 5m, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId });

            await db.SaveChangesAsync();
            return new
            {
                user.UserId,
                user.Username,
                LocA = locations[0].LocationId,
                LocB = locations[1].LocationId,
                LocC = locations[2].LocationId,
                Prod1Id = prod1.ProductId,
                Unit1Id = unit1.UnitId,
                Unit2Id = unit2.UnitId
            };
        });

        AuthenticateAs(seed.UserId, seed.Username, "CREATE_TRANSFER_ORDER", "CANCEL_TRANSFER_ORDER");

        // 3) تحويل منتجين أحدهما غير كافٍ (منتج1=20 متاح، منتج2=10 غير متاح لأن رصيده 5) -> فشل 400 وعدم خصم منتج 1!
        var partialFailRes = await Client.PostAsJsonAsync("/api/transferorders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            FromLocationId = seed.LocA,
            ToLocationId = seed.LocB,
            Notes = "فشل جزئي",
            Items = new[] { new { UnitId = seed.Unit1Id, Quantity = 20m }, new { UnitId = seed.Unit2Id, Quantity = 10m } }
        });
        partialFailRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        await ExecuteDbContextAsync(async db =>
        {
            (await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocA && b.ProductId == seed.Prod1Id)).Quantity.Should().Be(100m);
        });

        // 4) التحويل المتسلسل لمنتج 1: A->B (30)، ثم B->C (20)، ثم C->A (5)
        var t1Res = await Client.PostAsJsonAsync("/api/transferorders", new { IdempotencyKey = Guid.NewGuid(), FromLocationId = seed.LocA, ToLocationId = seed.LocB, Notes = "A->B", Items = new[] { new { UnitId = seed.Unit1Id, Quantity = 30m } } });
        var t2Res = await Client.PostAsJsonAsync("/api/transferorders", new { IdempotencyKey = Guid.NewGuid(), FromLocationId = seed.LocB, ToLocationId = seed.LocC, Notes = "B->C", Items = new[] { new { UnitId = seed.Unit1Id, Quantity = 20m } } });
        var t3Res = await Client.PostAsJsonAsync("/api/transferorders", new { IdempotencyKey = Guid.NewGuid(), FromLocationId = seed.LocC, ToLocationId = seed.LocA, Notes = "C->A", Items = new[] { new { UnitId = seed.Unit1Id, Quantity = 5m } } });

        t1Res.StatusCode.Should().Be(HttpStatusCode.Created);
        t2Res.StatusCode.Should().Be(HttpStatusCode.Created);
        t3Res.StatusCode.Should().Be(HttpStatusCode.Created);

        string no1 = JsonDocument.Parse(await t1Res.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;
        string no2 = JsonDocument.Parse(await t2Res.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;
        string no3 = JsonDocument.Parse(await t3Res.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;
        new[] { no1, no2, no3 }.Distinct().Should().HaveCount(3); // أرقام فريدة

        // التحقق من الأرصدة وثبات المجموع الكلي = 100 (A=75, B=10, C=15)
        var tIds = await ExecuteDbContextAsync(async db =>
        {
            var balA = (await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocA && b.ProductId == seed.Prod1Id)).Quantity;
            var balB = (await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocB && b.ProductId == seed.Prod1Id)).Quantity;
            var balC = (await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocC && b.ProductId == seed.Prod1Id)).Quantity;
            balA.Should().Be(75m);
            balB.Should().Be(10m);
            balC.Should().Be(15m);
            (balA + balB + balC).Should().Be(100m);

            return new
            {
                Id1 = (await db.TransferOrders.FirstAsync(t => t.TransferNumber == no1)).TransferId,
                Id2 = (await db.TransferOrders.FirstAsync(t => t.TransferNumber == no2)).TransferId,
                Id3 = (await db.TransferOrders.FirstAsync(t => t.TransferNumber == no3)).TransferId
            };
        });

        // 5) محاولة إلغاء التحويل 1 (30) بينما الفرع B لم يتبقَّ فيه إلا 10 -> مرفوضة 409 Conflict!
        (await Client.PutAsJsonAsync($"/api/transferorders/{tIds.Id1}/cancel", new { Reason = "مرفوض" })).StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 6) إلغاء السلسلة بالترتيب العكسي (3 ثم 2 ثم 1) -> يعود A=100 و B=0 و C=0
        (await Client.PutAsJsonAsync($"/api/transferorders/{tIds.Id3}/cancel", new { Reason = "عكس 3" })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.PutAsJsonAsync($"/api/transferorders/{tIds.Id2}/cancel", new { Reason = "عكس 2" })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.PutAsJsonAsync($"/api/transferorders/{tIds.Id1}/cancel", new { Reason = "عكس 1" })).StatusCode.Should().Be(HttpStatusCode.OK);

        await ExecuteDbContextAsync(async db =>
        {
            (await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocA && b.ProductId == seed.Prod1Id)).Quantity.Should().Be(100m);
            (await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocB && b.ProductId == seed.Prod1Id)).Quantity.Should().Be(0m);
            (await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocC && b.ProductId == seed.Prod1Id)).Quantity.Should().Be(0m);
        });
    }

    // 4. اختبار التزامن الحقيقي بنفس IdempotencyKey (Task.WhenAll) على /api/transferorders
    [Fact]
    public async Task TransferOrder_WhenTwoIdenticalIdempotencyRequestsArriveConcurrently_ShouldCreateOnlyOneTransfer()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var locations = await db.Locations.Where(l => l.IsActive).Take(2).ToListAsync();
            if (locations.Count < 2)
            {
                var loc2 = new Location { LocationName = $"فرع تزامن {Guid.NewGuid():N}"[..20], LocationType = locations[0].LocationType, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
                db.Locations.Add(loc2);
                await db.SaveChangesAsync();
                locations.Add(loc2);
            }

            var unit = await db.ProductUnits.Include(u => u.Product).FirstAsync(u => u.IsActive && u.Product.IsActive);
            decimal initialStock = Math.Round(20m * unit.PiecesPerUnit, 3);
            db.InventoryBalances.Add(new InventoryBalance { LocationId = locations[0].LocationId, ProductId = unit.ProductId, Quantity = initialStock, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId });
            await db.SaveChangesAsync();
            return new { user.UserId, user.Username, FromLoc = locations[0].LocationId, ToLoc = locations[1].LocationId, unit.UnitId, unit.ProductId, unit.PiecesPerUnit, InitialStock = initialStock };
        });

        AuthenticateAs(seed.UserId, seed.Username, "CREATE_TRANSFER_ORDER");

        var sharedKey = Guid.NewGuid();
        var payload = new
        {
            IdempotencyKey = sharedKey,
            FromLocationId = seed.FromLoc,
            ToLocationId = seed.ToLoc,
            Notes = "تزامن تحويل",
            Items = new[] { new { UnitId = seed.UnitId, Quantity = 2m } }
        };

        var responses = await Task.WhenAll(
            Client.PostAsJsonAsync("/api/transferorders", payload),
            Client.PostAsJsonAsync("/api/transferorders", payload));

        responses.Should().OnlyContain(r => r.IsSuccessStatusCode);
        string trf1 = JsonDocument.Parse(await responses[0].Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;
        string trf2 = JsonDocument.Parse(await responses[1].Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;
        trf1.Should().Be(trf2);

        await ExecuteDbContextAsync(async db =>
        {
            (await db.TransferOrders.CountAsync(t => t.IdempotencyKey == sharedKey)).Should().Be(1);
            var fromBal = await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.FromLoc && b.ProductId == seed.ProductId);
            fromBal.Quantity.Should().Be(Math.Round(seed.InitialStock - (2m * seed.PiecesPerUnit), 3));
        });
    }
}