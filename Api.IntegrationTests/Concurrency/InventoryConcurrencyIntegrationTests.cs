using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.IntegrationTests.Infrastructure;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Api.IntegrationTests.Concurrency;

public class InventoryConcurrencyIntegrationTests : IntegrationTestBase
{
    public InventoryConcurrencyIntegrationTests(CustomWebApplicationFactory factory) : base(factory) { }

    // 1. يفحص حماية المخزون ضد Lost Update والبيع بالسالب عند إرسال 6 فواتير متزامنة على صنف رصيده 10 حبات فقط (كل فاتورة تطلب 3 حبات -> تنجح 3 فقط ويتبقى 1)
    [Fact]
    public async Task CreateOrder_WhenSixConcurrentSalesExceedAvailableStock_ShouldPreventLostUpdateAndNegativeStock()
    {
        // Arrange: تجهيز منتج برصيد 10 حبات فقط ووردية مفتوحة
        var seed = await SeedProductsAndOpenPeriodAsync(initialStockPerProduct: 10m, productCount: 1);
        var product = seed.Products[0];

        AuthenticateAs(seed.UserId, seed.Username, "CREATE_ORDER");

        // Act: إرسال 6 طلبات بيع متزامنة (كل طلب يطلب 3 حبات -> المجموع المطلوب 18 بينما المتاح 10 فقط!)
        var tasks = Enumerable.Range(0, 6).Select(i =>
            Client.PostAsJsonAsync("/api/orders", new
            {
                IdempotencyKey = Guid.NewGuid(),
                PeriodId = seed.PeriodId,
                CustomerId = (int?)null,
                Notes = $"بيع متزامن #{i + 1}",
                Details = new[] { new { UnitId = product.UnitId, Quantity = 3m } },
                Payments = new[]
                {
                    new
                    {
                        MethodId = PaymentMethodConsts.Cash,
                        AccountId = SystemAccountConsts.MainCashAccountId,
                        CurrencyId = CurrencyConsts.YER,
                        Amount = 100_000m,
                        ReferenceNumber = (string?)null,
                        Notes = (string?)null
                    }
                }
            }));

        var responses = await Task.WhenAll(tasks);

        // Assert: يجب ألا يحدث أي خطأ خادم 500، وتنجح 3 فواتير فقط وتُرفض 3 بسبب عدم كفاية الرصيد
        responses.Should().NotContain(r => r.StatusCode == HttpStatusCode.InternalServerError);

        int succeededCount = responses.Count(r => r.IsSuccessStatusCode);
        int failedCount = responses.Count(r => !r.IsSuccessStatusCode);

        succeededCount.Should().Be(3, "الرصيد 10 حبات يكفي لـ 3 فواتير فقط (3 × 3 = 9 حبات)");
        failedCount.Should().Be(3);

        // التحقق الرياضي الصارم من SQL Server: الرصيد المتبقي = 1 تماماً ومجموع حركات InventoryLogs = -9 تماماً
        await ExecuteDbContextAsync(async db =>
        {
            var bal = await db.InventoryBalances.FirstAsync(
                b => b.LocationId == seed.LocationId && b.ProductId == product.ProductId);
            bal.Quantity.Should().Be(1m);

            var totalLoggedChange = await db.InventoryLogs
                .Where(l => l.LocationId == seed.LocationId && l.UnitId == product.UnitId && l.IsActive)
                .SumAsync(l => l.ChangeQuantity);
            totalLoggedChange.Should().Be(-9m);
        });
    }

    // 2. يفحص منع الـ Deadlock والـ Lost Update عند بيع منتجين بترتيب معكوس (A ثم B مقابل B ثم A) عبر 10 طلبات متزامنة
    [Fact]
    public async Task CreateOrder_WhenTenConcurrentOrdersRequestTwoProductsInReverseOrder_ShouldHaveZeroDeadlocksAndExactBalances()
    {
        // Arrange: تجهيز منتجين A و B برصيد 100 حبة لكل منهما
        var seed = await SeedProductsAndOpenPeriodAsync(initialStockPerProduct: 100m, productCount: 2);
        var prodA = seed.Products[0];
        var prodB = seed.Products[1];

        AuthenticateAs(seed.UserId, seed.Username, "CREATE_ORDER");

        // Act: 5 طلبات تطلب (A=2 ثم B=3) و 5 طلبات تطلب (B=3 ثم A=2) في نفس اللحظة!
        var tasks = Enumerable.Range(0, 10).Select(i =>
        {
            var details = i % 2 == 0
                ? new[] { new { UnitId = prodA.UnitId, Quantity = 2m }, new { UnitId = prodB.UnitId, Quantity = 3m } }
                : new[] { new { UnitId = prodB.UnitId, Quantity = 3m }, new { UnitId = prodA.UnitId, Quantity = 2m } };

            return Client.PostAsJsonAsync("/api/orders", new
            {
                IdempotencyKey = Guid.NewGuid(),
                PeriodId = seed.PeriodId,
                CustomerId = (int?)null,
                Notes = $"تزامن معكوس #{i + 1}",
                Details = details,
                Payments = new[]
                {
                    new
                    {
                        MethodId = PaymentMethodConsts.Cash,
                        AccountId = SystemAccountConsts.MainCashAccountId,
                        CurrencyId = CurrencyConsts.YER,
                        Amount = 100_000m,
                        ReferenceNumber = (string?)null,
                        Notes = (string?)null
                    }
                }
            });
        });

        var responses = await Task.WhenAll(tasks);

        // Assert: نجاح 100% لجميع الطلبات العشرة بدون أي Deadlock أو Conflict
        foreach (var res in responses)
        {
            var body = await res.Content.ReadAsStringAsync();
            res.IsSuccessStatusCode.Should().BeTrue($"فشل أحد الطلبات المتزامنة: {res.StatusCode} - {body}");
        }

        // التحقق من دقة الرصيدين (A: 100 - 20 = 80، B: 100 - 30 = 70) ومطابقة InventoryLogs
        await ExecuteDbContextAsync(async db =>
        {
            var balA = await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocationId && b.ProductId == prodA.ProductId);
            var balB = await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocationId && b.ProductId == prodB.ProductId);

            balA.Quantity.Should().Be(80m);
            balB.Quantity.Should().Be(70m);

            var logSumA = await db.InventoryLogs
                .Where(l => l.LocationId == seed.LocationId && l.UnitId == prodA.UnitId && l.IsActive)
                .SumAsync(l => l.ChangeQuantity);
            var logSumB = await db.InventoryLogs
                .Where(l => l.LocationId == seed.LocationId && l.UnitId == prodB.UnitId && l.IsActive)
                .SumAsync(l => l.ChangeQuantity);

            logSumA.Should().Be(-20m);
            logSumB.Should().Be(-30m);
        });
    }

    // 3. يفحص منع الإلغاء المزدوج (Double Cancel Race): إرسال 4 طلبات إلغاء متزامنة لنفس الفاتورة -> ينجح طلب واحد فقط ويعود المخزون مرة واحدة فقط
    [Fact]
    public async Task CancelOrder_WhenFourConcurrentCancelRequestsArrive_ShouldSucceedOnceAndRestoreStockOnlyOnce()
    {
        // Arrange: إنشاء فاتورة تبيع 4 حبات من أصل 20 حبة
        var seed = await SeedProductsAndOpenPeriodAsync(initialStockPerProduct: 20m, productCount: 1);
        var product = seed.Products[0];

        AuthenticateAs(seed.UserId, seed.Username, "CREATE_ORDER", "CANCEL_ORDER");

        var createRes = await Client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = seed.PeriodId,
            CustomerId = (int?)null,
            Notes = "فاتورة لاختبار الإلغاء المزدوج",
            Details = new[] { new { UnitId = product.UnitId, Quantity = 4m } },
            Payments = new[]
            {
                new
                {
                    MethodId = PaymentMethodConsts.Cash,
                    AccountId = SystemAccountConsts.MainCashAccountId,
                    CurrencyId = CurrencyConsts.YER,
                    Amount = 100_000m,
                    ReferenceNumber = (string?)null,
                    Notes = (string?)null
                }
            }
        });
        createRes.IsSuccessStatusCode.Should().BeTrue(await createRes.Content.ReadAsStringAsync());
        string receiptNo = JsonDocument.Parse(await createRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        int orderId = await ExecuteDbContextAsync(async db =>
            (await db.Orders.FirstAsync(o => o.ReceiptNumber == receiptNo)).OrderId);

        // Act: إرسال 4 طلبات إلغاء لنفس الفاتورة في نفس الملي ثانية!
        var cancelTasks = Enumerable.Range(0, 4).Select(i =>
            Client.PutAsJsonAsync($"/api/orders/{orderId}/cancel", new { Reason = $"محاولة إلغاء #{i + 1}" }));

        var responses = await Task.WhenAll(cancelTasks);

        // Assert: ينجح طلب واحد فقط (200 OK) وتُرفض الثلاثة الأخرى (409 Conflict)
        responses.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).Should().Be(3);

        // المخزون عاد إلى 20 بالضبط (وليس 24 أو 32!) وسجل ReturnIn واحد فقط
        await ExecuteDbContextAsync(async db =>
        {
            var bal = await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocationId && b.ProductId == product.ProductId);
            bal.Quantity.Should().Be(20m);

            var returnLogsCount = await db.InventoryLogs.CountAsync(
                l => l.OrderId == orderId && l.ReasonTypeId == InventoryReasonConsts.ReturnIn);
            returnLogsCount.Should().Be(1);
        });
    }

    // 4. يفحص منع تداخل مرتجعات المبيعات المتزامنة على نفس الفاتورة الأصلية: 4 طلبات متزامنة كل منها يُرجع 2 حبة من فاتورة فيها 3 حبات فقط -> ينجح مرتجع واحد فقط
    [Fact]
    public async Task CreateOrderReturn_WhenFourConcurrentReturnsExceedOriginalQuantity_ShouldAllowOnlyOneReturn()
    {
        // Arrange: فاتورة آجلة بـ 3 حبات من صنف قابل للإرجاع
        var seed = await SeedProductsAndOpenPeriodAsync(initialStockPerProduct: 20m, productCount: 1, createCustomer: true);
        var product = seed.Products[0];

        var reasonId = await ExecuteDbContextAsync(async db =>
            (await db.InventoryReasons.FirstAsync(r => r.IsActive && r.IsSalesReturnAllowed)).ReasonTypeId);

        AuthenticateAs(seed.UserId, seed.Username, "CREATE_ORDER", "CREATE_ORDER_RETURN");

        var createRes = await Client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = seed.PeriodId,
            CustomerId = seed.CustomerId,
            Notes = "فاتورة آجلة لاختبار تزامن المرتجعات",
            Details = new[] { new { UnitId = product.UnitId, Quantity = 3m } },
            Payments = (object?)null
        });
        createRes.IsSuccessStatusCode.Should().BeTrue(await createRes.Content.ReadAsStringAsync());
        string receiptNo = JsonDocument.Parse(await createRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        var orderInfo = await ExecuteDbContextAsync(async db =>
        {
            var o = await db.Orders.Include(x => x.OrderDetails).FirstAsync(x => x.ReceiptNumber == receiptNo);
            return new { o.OrderId, DetailId = o.OrderDetails.First().OrderDetailId };
        });

        // Act: 4 طلبات مرتجع متزامنة كل طلب يحاول إرجاع 2 حبة من أصل 3 حبات!
        var returnTasks = Enumerable.Range(0, 4).Select(i =>
            Client.PostAsJsonAsync($"/api/orders/{orderInfo.OrderId}/returns", new
            {
                IdempotencyKey = Guid.NewGuid(),
                PeriodId = seed.PeriodId,
                Notes = $"مرتجع متزامن #{i + 1}",
                Items = new[]
                {
                    new
                    {
                        OrderDetailId = orderInfo.DetailId,
                        QuantityReturned = 2m,
                        DamagedQuantity = 0m,
                        ReasonTypeId = reasonId
                    }
                }
            }));

        var responses = await Task.WhenAll(returnTasks);

        // Assert: ينجح مرتجع واحد فقط (بـ 2 حبة) وتُرفض البقية (المتبقي حبة واحدة فقط < 2)
        responses.Should().NotContain(r => r.StatusCode == HttpStatusCode.InternalServerError);
        responses.Count(r => r.IsSuccessStatusCode).Should().Be(1);
        responses.Count(r => !r.IsSuccessStatusCode).Should().Be(3);

        await ExecuteDbContextAsync(async db =>
        {
            var totalReturned = await db.OrderReturnItems
                .Where(ri => ri.OrderDetailId == orderInfo.DetailId && ri.IsActive && ri.Return.IsActive)
                .SumAsync(ri => ri.QuantityReturned);
            totalReturned.Should().Be(2m);

            // الرصيد النهائي = 20 - 3 (بيع) + 2 (مرتجع) = 19 بالضبط
            var bal = await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocationId && b.ProductId == product.ProductId);
            bal.Quantity.Should().Be(19m);
        });
    }

    // 5. يفحص حماية التسويات الجردية السالبة المتزامنة ضد الرصيد السالب والـ Lost Update (رصيد 10، 5 طلبات كل منها -4 -> تنجح عمليتان فقط ويتبقى 2)
    [Fact]
    public async Task AdjustInventoryStock_WhenFiveConcurrentNegativeAdjustmentsArrive_ShouldPreventNegativeStock()
    {
        // Arrange: منتج برصيد 10 حبات
        var seed = await SeedProductsAndOpenPeriodAsync(initialStockPerProduct: 10m, productCount: 1);
        var product = seed.Products[0];

        int adjReasonId = await ExecuteDbContextAsync(async db =>
            (await db.InventoryReasons.FirstAsync(r => r.IsActive && r.IsAdjustmentAllowed)).ReasonTypeId);

        AuthenticateAs(seed.UserId, seed.Username, "ADJUST_INVENTORY_STOCK");

        // Act: 5 تسويات جردية متزامنة كل منها تخصم -4 حبات
        var adjustTasks = Enumerable.Range(0, 5).Select(i =>
            Client.PostAsJsonAsync("/api/inventory/adjust", new
            {
                LocationId = seed.LocationId,
                UnitId = product.UnitId,
                QuantityChange = -4m,
                ReasonTypeId = adjReasonId,
                Notes = $"تسوية تالف متزامنة #{i + 1}"
            }));

        var responses = await Task.WhenAll(adjustTasks);

        // Assert: تنجح عمليتان فقط (-8 حبات) وتُرفض 3 عمليات، والرصيد النهائي = 2 تماماً
        responses.Should().NotContain(r => r.StatusCode == HttpStatusCode.InternalServerError);
        responses.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(2);
        responses.Count(r => r.StatusCode == HttpStatusCode.BadRequest).Should().Be(3);

        await ExecuteDbContextAsync(async db =>
        {
            var bal = await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocationId && b.ProductId == product.ProductId);
            bal.Quantity.Should().Be(2m);

            var logSum = await db.InventoryLogs
                .Where(l => l.LocationId == seed.LocationId && l.UnitId == product.UnitId && l.IsActive)
                .SumAsync(l => l.ChangeQuantity);
            logSum.Should().Be(-8m);
        });
    }

    #region Seed Helper

    private sealed record SeedProduct(int ProductId, int UnitId);

    private sealed record SeedContext(
        int UserId,
        string Username,
        int LocationId,
        int PeriodId,
        int? CustomerId,
        List<SeedProduct> Products);

    private async Task<SeedContext> SeedProductsAndOpenPeriodAsync(
        decimal initialStockPerProduct,
        int productCount,
        bool createCustomer = false)
    {
        return await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);
            var category = await db.Categories.FirstAsync(c => c.IsActive);
            var taxClass = await db.TaxClasses.FirstAsync(t => t.IsActive);

            var period = new Period
            {
                RegisterId = register.RegisterId,
                Name = $"وردية تزامن {Guid.NewGuid():N}"[..24],
                StartDate = DateTime.UtcNow.AddHours(-1),
                OpenedByUserId = user.UserId,
                OpeningCashYer = 50_000m,
                IsClosed = false,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.Periods.Add(period);

            int? customerId = null;
            if (createCustomer)
            {
                var customer = new Customer
                {
                    Name = $"عميل تزامن {Guid.NewGuid():N}"[..24],
                    Phone = $"77{Random.Shared.Next(1000000, 9999999)}",
                    DefaultCurrencyId = CurrencyConsts.YER,
                    CreditLimit = 10_000_000m,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = user.UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = user.UserId
                };
                db.Customers.Add(customer);
                await db.SaveChangesAsync();
                customerId = customer.CustomerId;
            }

            var seededProducts = new List<SeedProduct>();
            for (int i = 0; i < productCount; i++)
            {
                var product = new Product
                {
                    Name = $"صنف تزامن {i + 1}-{Guid.NewGuid():N}"[..26],
                    CategoryId = category.CategoryId,
                    TaxClassId = taxClass.TaxClassId,
                    MinStockLevel = 1m,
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
                    Barcode = $"C{i}-{Guid.NewGuid():N}"[..16],
                    PiecesPerUnit = 1m,
                    CurrencyId = CurrencyConsts.YER,
                    SalePrice = 500m,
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
                    EffectivePrice = 500m,
                    EffectiveCost = 300m,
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
                    Quantity = initialStockPerProduct,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = user.UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = user.UserId
                });

                seededProducts.Add(new SeedProduct(product.ProductId, unit.UnitId));
            }

            await db.SaveChangesAsync();
            return new SeedContext(user.UserId, user.Username, register.LocationId, period.PeriodId, customerId, seededProducts);
        });
    }

    #endregion
}