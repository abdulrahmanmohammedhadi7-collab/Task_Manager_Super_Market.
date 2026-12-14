using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Api.IntegrationTests.Infrastructure;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Api.IntegrationTests.Concurrency;

public class PeriodsAndDrawerConcurrencyIntegrationTests : IntegrationTestBase
{
    public PeriodsAndDrawerConcurrencyIntegrationTests(CustomWebApplicationFactory factory) : base(factory) { }

    // 1. يفحص منع فتح أكثر من وردية مفتوحة لنفس الكاشير عند وصول 4 طلبات فتح متزامنة (Task.WhenAll) -> ينجح طلب واحد 201 وتُرفض الثلاثة بـ 409
    [Fact]
    public async Task OpenPeriod_WhenSameCashierSendsFourConcurrentOpenRequests_ShouldSucceedOnceAndReturn409ForOthers()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);
            return new { user.UserId, user.Username, register.RegisterId };
        });

        AuthenticateAs(seed.UserId, seed.Username, "OPEN_PERIOD");

        var tasks = Enumerable.Range(0, 4).Select(i =>
            Client.PostAsJsonAsync("/api/periods/open", new
            {
                RegisterId = seed.RegisterId,
                Name = $"وردية متزامنة #{i + 1}",
                OpeningCashYER = 10_000m
            }));

        var responses = await Task.WhenAll(tasks);

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).Should().Be(3);

        await ExecuteDbContextAsync(async db =>
        {
            var openCount = await db.Periods.CountAsync(p => p.OpenedByUserId == seed.UserId && !p.IsClosed && p.IsActive);
            openCount.Should().Be(1);
        });
    }

    // 2. يفحص منع كاشيرين مختلفين من فتح وردية على نفس الجهاز (Register) في نفس اللحظة -> ينجح كاشير واحد 201 ويُرفض الثاني 409
    [Fact]
    public async Task OpenPeriod_WhenTwoDifferentCashiersOpenOnSameRegisterConcurrently_ShouldAllowOnlyOne()
    {
        var seed = await EnsureTwoCashiersAndTwoRegistersAsync();

        using var client1 = CreateAuthenticatedClient(seed.User1Id, seed.User1Name, "OPEN_PERIOD");
        using var client2 = CreateAuthenticatedClient(seed.User2Id, seed.User2Name, "OPEN_PERIOD");

        var responses = await Task.WhenAll(
            client1.PostAsJsonAsync("/api/periods/open", new { RegisterId = seed.Register1Id, Name = "وردية كاشير 1", OpeningCashYER = 5_000m }),
            client2.PostAsJsonAsync("/api/periods/open", new { RegisterId = seed.Register1Id, Name = "وردية كاشير 2", OpeningCashYER = 5_000m }));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).Should().Be(1);

        await ExecuteDbContextAsync(async db =>
        {
            var openOnReg = await db.Periods.CountAsync(p => p.RegisterId == seed.Register1Id && !p.IsClosed && p.IsActive);
            openOnReg.Should().Be(1);
        });
    }

    // 3. يفحص عزل درج الكاشير: كاشير 1 في درجه 100,000 وكاشير 2 في درجه 0 -> يُمنع كاشير 2 من رد نقدي رغم امتلاء الحساب #1 الإجمالي!
    [Fact]
    public async Task CashDrawerIsolation_WhenCashier2HasEmptyDrawerWhileCashier1Has100K_ShouldBlockCashier2CashRefund()
    {
        var seed = await EnsureTwoCashiersAndTwoRegistersAsync(createProduct: true);

        int returnReasonId = await ExecuteDbContextAsync(async db =>
            (await db.InventoryReasons.FirstAsync(r => r.IsActive && r.IsSalesReturnAllowed)).ReasonTypeId);

        using var client1 = CreateAuthenticatedClient(seed.User1Id, seed.User1Name, "OPEN_PERIOD", "CREATE_ORDER", "CLOSE_PERIOD");
        using var client2 = CreateAuthenticatedClient(seed.User2Id, seed.User2Name, "OPEN_PERIOD", "CREATE_ORDER", "CREATE_ORDER_RETURN", "CLOSE_PERIOD");

        // 1) كاشير 1 يفتح ورديته بـ 100,000 ريال، وكاشير 2 يفتح ورديته على جهاز ثانٍ بـ 0 ريال
        var open1 = await client1.PostAsJsonAsync("/api/periods/open", new { RegisterId = seed.Register1Id, Name = "درج كاشير 1", OpeningCashYER = 100_000m });
        var open2 = await client2.PostAsJsonAsync("/api/periods/open", new { RegisterId = seed.Register2Id, Name = "درج كاشير 2", OpeningCashYER = 0m });
        open1.StatusCode.Should().Be(HttpStatusCode.Created);
        open2.StatusCode.Should().Be(HttpStatusCode.Created);

        int period1Id = JsonDocument.Parse(await open1.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();
        int period2Id = JsonDocument.Parse(await open2.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        // 2) كاشير 1 يبيع فاتورة كاش بـ 2 حبة (يدخل النقد لدرج كاشير 1)
        var sale1 = await client1.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = period1Id,
            CustomerId = (int?)null,
            Notes = "بيع كاشير 1",
            Details = new[] { new { UnitId = seed.UnitId!.Value, Quantity = 2m } },
            Payments = new[] { new { MethodId = PaymentMethodConsts.Cash, AccountId = SystemAccountConsts.MainCashAccountId, CurrencyId = CurrencyConsts.YER, Amount = 10_000m, ReferenceNumber = (string?)null, Notes = (string?)null } }
        });
        sale1.IsSuccessStatusCode.Should().BeTrue(await sale1.Content.ReadAsStringAsync());
        string receipt1 = JsonDocument.Parse(await sale1.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        var order1Info = await ExecuteDbContextAsync(async db =>
        {
            var o = await db.Orders.Include(x => x.OrderDetails).FirstAsync(x => x.ReceiptNumber == receipt1);
            return new { o.OrderId, o.TotalAmountYer, DetailId = o.OrderDetails.First().OrderDetailId };
        });

        // 3) كاشير 2 (درجه = 0) يحاول عمل مرتجع نقدي لنفس الفاتورة -> يجب أن يُرفض رغم وجود > 100,000 في الحساب #1 الإجمالي!
        var blockedRefund = await client2.PostAsJsonAsync($"/api/orders/{order1Info.OrderId}/returns", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = period2Id,
            Notes = "محاولة صرف من درج فارغ",
            Items = new[] { new { OrderDetailId = order1Info.DetailId, QuantityReturned = 1m, DamagedQuantity = 0m, ReasonTypeId = returnReasonId } }
        });
        blockedRefund.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await blockedRefund.Content.ReadAsStringAsync()).Should().Contain("درج الوردية");

        // 4) كاشير 2 يبيع فاتورة نقدية بـ 4 حبات (يدخل لدرجه 2,000 ريال) -> الآن ينجح المرتجع النقدي!
        var sale2 = await client2.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = period2Id,
            CustomerId = (int?)null,
            Notes = "بيع كاشير 2",
            Details = new[] { new { UnitId = seed.UnitId!.Value, Quantity = 4m } },
            Payments = new[] { new { MethodId = PaymentMethodConsts.Cash, AccountId = SystemAccountConsts.MainCashAccountId, CurrencyId = CurrencyConsts.YER, Amount = 10_000m, ReferenceNumber = (string?)null, Notes = (string?)null } }
        });
        sale2.IsSuccessStatusCode.Should().BeTrue(await sale2.Content.ReadAsStringAsync());

        var allowedRefund = await client2.PostAsJsonAsync($"/api/orders/{order1Info.OrderId}/returns", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = period2Id,
            Notes = "مرتجع بعد توفر النقد في درج كاشير 2",
            Items = new[] { new { OrderDetailId = order1Info.DetailId, QuantityReturned = 1m, DamagedQuantity = 0m, ReasonTypeId = returnReasonId } }
        });
        allowedRefund.StatusCode.Should().Be(HttpStatusCode.Created, await allowedRefund.Content.ReadAsStringAsync());
    }

    // 4. يفحص تزامن إغلاق الوردية (ClosePeriod) مع 5 فواتير بيع في نفس اللحظة -> تطابق ExpectedCashYer 100% مع كل الفواتير الناجحة ومنع أي تسرب بعد الإغلاق
    [Fact]
    public async Task ClosePeriod_ConcurrentWithFiveSalesOnSamePeriod_ShouldHaveExactExpectedCashMatch()
    {
        var seed = await EnsureTwoCashiersAndTwoRegistersAsync(createProduct: true);
        AuthenticateAs(seed.User1Id, seed.User1Name, "OPEN_PERIOD", "CLOSE_PERIOD", "CREATE_ORDER");

        var openRes = await Client.PostAsJsonAsync("/api/periods/open", new
        {
            RegisterId = seed.Register1Id,
            Name = "وردية سباق الإغلاق",
            OpeningCashYER = 10_000m
        });
        openRes.StatusCode.Should().Be(HttpStatusCode.Created);
        int periodId = JsonDocument.Parse(await openRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        // إطلاق 5 فواتير بيع + طلبي إغلاق لنفس الوردية في نفس الملي ثانية!
        var saleTasks = Enumerable.Range(0, 5).Select(i =>
            Client.PostAsJsonAsync("/api/orders", new
            {
                IdempotencyKey = Guid.NewGuid(),
                PeriodId = periodId,
                CustomerId = (int?)null,
                Notes = $"بيع متزامن مع الإغلاق #{i + 1}",
                Details = new[] { new { UnitId = seed.UnitId!.Value, Quantity = 1m } },
                Payments = new[] { new { MethodId = PaymentMethodConsts.Cash, AccountId = SystemAccountConsts.MainCashAccountId, CurrencyId = CurrencyConsts.YER, Amount = 5_000m, ReferenceNumber = (string?)null, Notes = (string?)null } }
            })).ToList();

        var closeTasks = new[]
        {
            Client.PostAsJsonAsync($"/api/periods/{periodId}/close", new { ActualCashYER = 10_000m, ClosingNotes = "إغلاق 1" }),
            Client.PostAsJsonAsync($"/api/periods/{periodId}/close", new { ActualCashYER = 10_000m, ClosingNotes = "إغلاق 2" })
        };

        await Task.WhenAll(saleTasks.Cast<Task>().Concat(closeTasks));

        var closeResponses = await Task.WhenAll(closeTasks);
        closeResponses.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(1, "يجب أن ينجح طلب إغلاق واحد فقط (منع Double Close)");
        closeResponses.Count(r => r.StatusCode == HttpStatusCode.Conflict).Should().Be(1);

        // التحقق الرياضي الصارم من SQL Server: ExpectedCashYer المحفوظ في الوردية يساوي بالضبط 10,000 + مجموع حركات الدرج الفعلية (بدون حركة التسوية)!
        await ExecuteDbContextAsync(async db =>
        {
            var closedPeriod = await db.Periods.FirstAsync(p => p.PeriodId == periodId);
            closedPeriod.IsClosed.Should().BeTrue();

            var nonAdjMovements = await db.CashTransactions
                .Where(ct => ct.PeriodId == periodId
                          && ct.AccountId == SystemAccountConsts.MainCashAccountId
                          && ct.IsActive
                          && ct.TransactionType != TransactionTypes.Adjustment)
                .SumAsync(ct => ct.IsIncome ? ct.AmountYer : -ct.AmountYer);

            closedPeriod.ExpectedCashYer.Should().Be(closedPeriod.OpeningCashYer + nonAdjMovements);
        });
    }

    #region Helpers

    private HttpClient CreateAuthenticatedClient(int userId, string username, params string[] permissions)
    {
        var client = Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });

        using var scope = Factory.Services.CreateScope();
        var jwtProvider = scope.ServiceProvider.GetRequiredService<IJwtProvider>();
        string token = jwtProvider.GenerateToken(
            new User { UserId = userId, Username = username, IsActive = true },
            permissions.ToList());

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private sealed record TwoCashiersSeed(
        int User1Id, string User1Name,
        int User2Id, string User2Name,
        int Register1Id, int Register2Id,
        int LocationId, int? UnitId);

    private async Task<TwoCashiersSeed> EnsureTwoCashiersAndTwoRegistersAsync(bool createProduct = false)
    {
        return await ExecuteDbContextAsync(async db =>
        {
            var activeUsers = await db.Users.Where(u => u.IsActive).Take(2).ToListAsync();
            if (activeUsers.Count < 2)
            {
                var u2 = new User
                {
                    Username = $"cashier2_{Guid.NewGuid():N}"[..20],
                //    FullName = "كاشير اختبار ثاني",
                    PasswordHash = activeUsers[0].PasswordHash,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = activeUsers[0].UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = activeUsers[0].UserId
                };
                db.Users.Add(u2);
                await db.SaveChangesAsync();
                activeUsers.Add(u2);
            }

            var reg1 = await db.Registers.FirstAsync(r => r.IsActive);
            var reg2 = await db.Registers.FirstOrDefaultAsync(r => r.IsActive && r.LocationId == reg1.LocationId && r.RegisterId != reg1.RegisterId);
            if (reg2 == null)
            {
                reg2 = new Register
                {
                    RegisterName = $"جهاز 2-{Guid.NewGuid():N}"[..20],
                    LocationId = reg1.LocationId,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = activeUsers[0].UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = activeUsers[0].UserId
                };
                db.Registers.Add(reg2);
                await db.SaveChangesAsync();
            }

            int? unitId = null;
            if (createProduct)
            {
                var cat = await db.Categories.FirstAsync(c => c.IsActive);
                var tax = await db.TaxClasses.FirstAsync(t => t.IsActive);

                var prod = new Product
                {
                    Name = $"صنف درج {Guid.NewGuid():N}"[..24],
                    CategoryId = cat.CategoryId,
                    TaxClassId = tax.TaxClassId,
                    MinStockLevel = 1m,
                    IsReturnable = true,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = activeUsers[0].UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = activeUsers[0].UserId
                };
                db.Products.Add(prod);
                await db.SaveChangesAsync();

                var unit = new ProductUnit
                {
                    ProductId = prod.ProductId,
                    UnitName = "حبة",
                    Barcode = $"DRW-{Guid.NewGuid():N}"[..16],
                    PiecesPerUnit = 1m,
                    CurrencyId = CurrencyConsts.YER,
                    SalePrice = 500m,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = activeUsers[0].UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = activeUsers[0].UserId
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
                    CreatedBy = activeUsers[0].UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = activeUsers[0].UserId
                });

                db.InventoryBalances.Add(new InventoryBalance
                {
                    LocationId = reg1.LocationId,
                    ProductId = prod.ProductId,
                    Quantity = 100m,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = activeUsers[0].UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = activeUsers[0].UserId
                });

                await db.SaveChangesAsync();
                unitId = unit.UnitId;
            }

            return new TwoCashiersSeed(
                activeUsers[0].UserId, activeUsers[0].Username,
                activeUsers[1].UserId, activeUsers[1].Username,
                reg1.RegisterId, reg2.RegisterId,
                reg1.LocationId, unitId);
        });
    }

    #endregion
}