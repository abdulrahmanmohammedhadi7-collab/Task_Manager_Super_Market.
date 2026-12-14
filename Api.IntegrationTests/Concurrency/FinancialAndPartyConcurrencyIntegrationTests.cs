using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Api.IntegrationTests.Infrastructure;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Api.IntegrationTests.Concurrency;

public class FinancialAndPartyConcurrencyIntegrationTests : IntegrationTestBase
{
    public FinancialAndPartyConcurrencyIntegrationTests(CustomWebApplicationFactory factory) : base(factory) { }

    // 1. يفحص حماية الحساب المالي المشترك (بنك/خزينة) من السحب الزائد المتزامن: رصيد 100,000 و 5 مصروفات متزامنة كل منها 30,000 -> تنجح 3 فقط ويتبقى 10,000 تماماً
    [Fact]
    public async Task CreateExpense_WhenFiveConcurrentExpensesExceedSharedBankBalance_ShouldPreventOverdraft()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);

            var bank = new FinancialAccount
            {
                AccountName = $"بنك تزامن {Guid.NewGuid():N}"[..22],
                AccountTypeId = AccountTypeConsts.Bank,
                BaseCurrencyId = CurrencyConsts.YER,
                IsSystem = false,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.FinancialAccounts.Add(bank);

            var expCat = await db.ExpenseCategories.FirstOrDefaultAsync(e => e.IsActive);
            if (expCat == null)
            {
                expCat = new ExpenseCategory
                {
                    Name = "مصروف تزامن",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = user.UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = user.UserId
                };
                db.ExpenseCategories.Add(expCat);
            }

            await db.SaveChangesAsync();
            return new { user.UserId, user.Username, BankId = bank.AccountId, expCat.ExpenseCategoryId };
        });

        AuthenticateAs(seed.UserId, seed.Username, "RECORD_CAPITAL_MOVEMENT", "CREATE_EXPENSE");

        // إيداع 100,000 يمني في الحساب البنكي المشترك
        var depositRes = await Client.PostAsJsonAsync("/api/cashtransactions/capital", new
        {
            AccountId = seed.BankId,
            MethodId = PaymentMethodConsts.BankTransfer,
            CurrencyId = CurrencyConsts.YER,
            OriginalAmount = 100_000m,
            ExchangeRate = 1m,
            IsDeposit = true,
            PeriodId = (int?)null,
            ReferenceNumber = $"DEP-{Guid.NewGuid():N}"[..14],
            Notes = "تمويل حساب مشترك"
        });
        depositRes.StatusCode.Should().Be(HttpStatusCode.Created, await depositRes.Content.ReadAsStringAsync());

        // Act: إطلاق 5 مصروفات متزامنة كل منها 30,000 (المطلوب 150,000 والمتاح 100,000 فقط!)
        var tasks = Enumerable.Range(0, 5).Select(i =>
            Client.PostAsJsonAsync("/api/cashtransactions/expenses", new
            {
                ExpenseCategoryId = seed.ExpenseCategoryId,
                AccountId = seed.BankId,
                MethodId = PaymentMethodConsts.BankTransfer,
                CurrencyId = CurrencyConsts.YER,
                OriginalAmount = 30_000m,
                ExchangeRate = 1m,
                PeriodId = (int?)null,
                ReferenceNumber = $"EXP-{i}-{Guid.NewGuid():N}"[..16],
                Notes = $"مصروف متزامن #{i + 1}"
            }));

        var responses = await Task.WhenAll(tasks);

        // Assert: لا خطأ 500، تنجح 3 فقط (90,000) وتُرفض 2، والرصيد النهائي = 10,000 تماماً (وليس سالباً!)
        responses.Should().NotContain(r => r.StatusCode == HttpStatusCode.InternalServerError);
        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(3);
        responses.Count(r => r.StatusCode == HttpStatusCode.BadRequest).Should().Be(2);

        (await GetAccountBalanceAsync(seed.BankId)).Should().Be(10_000m);
    }

    // 2. يفحص منع الـ Deadlock عند التحويل المالي المتعاكس المتزامن بين بنكين (Bank1 -> Bank2 و Bank2 -> Bank1) عبر 6 طلبات متزامنة
    [Fact]
    public async Task TransferCash_WhenSixOppositeConcurrentTransfersRunBetweenTwoBanks_ShouldHaveZeroDeadlocksAndExactBalances()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);

            var bank1 = new FinancialAccount { AccountName = $"بنك أ {Guid.NewGuid():N}"[..20], AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = 1, IsSystem = false, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            var bank2 = new FinancialAccount { AccountName = $"بنك ب {Guid.NewGuid():N}"[..20], AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = 1, IsSystem = false, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.FinancialAccounts.AddRange(bank1, bank2);
            await db.SaveChangesAsync();

            return new { user.UserId, user.Username, Bank1Id = bank1.AccountId, Bank2Id = bank2.AccountId };
        });

        AuthenticateAs(seed.UserId, seed.Username, "RECORD_CAPITAL_MOVEMENT", "TRANSFER_CASH");

        // تمويل كل بنك بـ 200,000 ريال
        (await Client.PostAsJsonAsync("/api/cashtransactions/capital", new { AccountId = seed.Bank1Id, MethodId = PaymentMethodConsts.BankTransfer, CurrencyId = 1, OriginalAmount = 200_000m, ExchangeRate = 1m, IsDeposit = true, PeriodId = (int?)null, ReferenceNumber = $"B1-{Guid.NewGuid():N}"[..14], Notes = "تمويل 1" })).StatusCode.Should().Be(HttpStatusCode.Created);
        (await Client.PostAsJsonAsync("/api/cashtransactions/capital", new { AccountId = seed.Bank2Id, MethodId = PaymentMethodConsts.BankTransfer, CurrencyId = 1, OriginalAmount = 200_000m, ExchangeRate = 1m, IsDeposit = true, PeriodId = (int?)null, ReferenceNumber = $"B2-{Guid.NewGuid():N}"[..14], Notes = "تمويل 2" })).StatusCode.Should().Be(HttpStatusCode.Created);

        // Act: 3 تحويلات من Bank1 -> Bank2 و 3 تحويلات معاكسة من Bank2 -> Bank1 في نفس اللحظة!
        var tasks = Enumerable.Range(0, 6).Select(i =>
        {
            bool forward = i % 2 == 0;
            return Client.PostAsJsonAsync("/api/cashtransactions/transfers", new
            {
                FromAccountId = forward ? seed.Bank1Id : seed.Bank2Id,
                ToAccountId = forward ? seed.Bank2Id : seed.Bank1Id,
                MethodId = PaymentMethodConsts.BankTransfer,
                CurrencyId = CurrencyConsts.YER,
                OriginalAmount = 10_000m,
                ExchangeRate = 1m,
                PeriodId = (int?)null,
                ReferenceNumber = $"TR-{i}-{Guid.NewGuid():N}"[..16],
                Notes = $"تحويل متعاكس #{i + 1}"
            });
        });

        var responses = await Task.WhenAll(tasks);

        // Assert: نجاح 100% لجميع التحويلات الستة بدون Deadlock وثبات الأرصدة بدقة
        foreach (var res in responses)
        {
            var body = await res.Content.ReadAsStringAsync();
            res.StatusCode.Should().Be(HttpStatusCode.Created, $"فشل تحويل متزامن: {body}");
        }

        (await GetAccountBalanceAsync(seed.Bank1Id)).Should().Be(200_000m);
        (await GetAccountBalanceAsync(seed.Bank2Id)).Should().Be(200_000m);
    }

    // 3. يفحص حماية سقف الائتمان (CreditLimit) للعميل ضد 5 فواتير آجلة متزامنة من كاشيرين مختلفين -> يستحيل تجاوز السقف المسموح
    [Fact]
    public async Task CreateOrder_WhenTwoCashiersSellOnCreditConcurrentlyToSameCustomer_ShouldNeverExceedCreditLimit()
    {
        // Arrange: عميل بسقف ائتمان محدد (2,500 ريال)، وصنف سعره 500 ريال (فكل فاتورة بكمية 2 >= 1,000 ريال)، وكاشيران بورديتين مفتوحتين
        const decimal creditLimit = 2_500m;
        var seed = await SeedCustomerAndTwoCashiersAsync(creditLimit);

        using var client1 = CreateAuthenticatedClient(seed.User1Id, seed.User1Name, "CREATE_ORDER");
        using var client2 = CreateAuthenticatedClient(seed.User2Id, seed.User2Name, "CREATE_ORDER");

        // Act: 5 فواتير آجلة متزامنة لنفس العميل (موزعة بين الكاشير 1 والكاشير 2)
        var tasks = Enumerable.Range(0, 5).Select(i =>
        {
            var client = i % 2 == 0 ? client1 : client2;
            int periodId = i % 2 == 0 ? seed.Period1Id : seed.Period2Id;

            return client.PostAsJsonAsync("/api/orders", new
            {
                IdempotencyKey = Guid.NewGuid(),
                PeriodId = periodId,
                CustomerId = seed.CustomerId,
                Notes = $"بيع آجل متزامن #{i + 1}",
                Details = new[] { new { UnitId = seed.UnitId, Quantity = 2m } }, // >= 1,000 ريال لكل فاتورة
                Payments = (object?)null
            });
        });

        var responses = await Task.WhenAll(tasks);

        // Assert: لا خطأ 500، تنجح بعض الفواتير وتُرفض البقية، ومديونية العميل في SQL لا تتجاوز سقف الائتمان أبداً!
        responses.Should().NotContain(r => r.StatusCode == HttpStatusCode.InternalServerError);
        responses.Count(r => r.IsSuccessStatusCode).Should().BeGreaterThanOrEqualTo(1);
        responses.Count(r => !r.IsSuccessStatusCode).Should().BeGreaterThanOrEqualTo(2);

        await ExecuteDbContextAsync(async db =>
        {
            var custView = await db.ViewCustomerFullDetails.FirstAsync(v => v.CustomerId == seed.CustomerId);
            custView.NetBalance.Should().BeLessThanOrEqualTo(creditLimit, "يجب ألا يتجاوز صافي مديونية العميل سقف الائتمان أبداً عند التزامن!");
            custView.NetBalance.Should().BeGreaterThan(0m);
        });
    }

    // 4. يفحص حماية توزيع FIFO في سندات قبض العميل عند وصول 4 سندات قبض متزامنة كل منها يسدد 60% من الدين -> ينجح سند واحد فقط ولا ينخفض الدين للسالب!
    [Fact]
    public async Task CreateCustomerReceipt_WhenFourConcurrentReceiptsEachPay60PercentOfDebt_ShouldAllowOnlyOneAndKeepFifoConsistent()
    {
        var seed = await SeedCustomerAndTwoCashiersAsync(creditLimit: 100_000m);
        AuthenticateAs(seed.User1Id, seed.User1Name, "CREATE_ORDER", "CREATE_CUSTOMER_RECEIPT");

        // إنشاء فاتورتين آجلتين للعميل
        var o1 = await Client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = seed.Period1Id,
            CustomerId = seed.CustomerId,
            Notes = "فاتورة FIFO 1",
            Details = new[] { new { UnitId = seed.UnitId, Quantity = 2m } },
            Payments = (object?)null
        });
        var o2 = await Client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = seed.Period1Id,
            CustomerId = seed.CustomerId,
            Notes = "فاتورة FIFO 2",
            Details = new[] { new { UnitId = seed.UnitId, Quantity = 2m } },
            Payments = (object?)null
        });
        o1.IsSuccessStatusCode.Should().BeTrue(await o1.Content.ReadAsStringAsync());
        o2.IsSuccessStatusCode.Should().BeTrue(await o2.Content.ReadAsStringAsync());

        decimal totalDebt = await ExecuteDbContextAsync(async db =>
            (await db.ViewCustomerFullDetails.FirstAsync(v => v.CustomerId == seed.CustomerId)).NetBalance);

        // كل سند قبض يحاول سداد 60% من الدين الكلي -> لا يمكن نجاح أكثر من سند واحد لأن 60% + 60% = 120% > 100%!
        decimal sixtyPercent = Math.Round(totalDebt * 0.60m, 2);

        // Act: 4 سندات قبض متزامنة لنفس العميل!
        var receiptTasks = Enumerable.Range(0, 4).Select(i =>
            Client.PostAsJsonAsync($"/api/customers/{seed.CustomerId}/receipts", new
            {
                IdempotencyKey = Guid.NewGuid(),
                PeriodId = seed.Period1Id,
                Notes = $"سند FIFO متزامن #{i + 1}",
                Payments = new[]
                {
                    new
                    {
                        MethodId = PaymentMethodConsts.Cash,
                        AccountId = SystemAccountConsts.MainCashAccountId,
                        CurrencyId = CurrencyConsts.YER,
                        Amount = sixtyPercent,
                        ReferenceNumber = (string?)null
                    }
                },
                SpecificInvoiceIdsToPay = Array.Empty<int>()
            }));

        var responses = await Task.WhenAll(receiptTasks);

        // Assert: ينجح سند قبض واحد فقط (200 OK) وتُرفض الثلاثة الأخرى لأن المتبقي (40%) أقل من (60%)!
        responses.Should().NotContain(r => r.StatusCode == HttpStatusCode.InternalServerError);
        responses.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.BadRequest).Should().Be(3);

        await ExecuteDbContextAsync(async db =>
        {
            var custView = await db.ViewCustomerFullDetails.FirstAsync(v => v.CustomerId == seed.CustomerId);
            custView.NetBalance.Should().Be(totalDebt - sixtyPercent);
        });
    }

    #region Helpers

    private async Task<decimal> GetAccountBalanceAsync(int accountId)
    {
        using var scope = Factory.Services.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IFinancialAccountRepository>();
        var balances = await repo.GetAccountBalancesAsync(new[] { accountId });
        return balances.TryGetValue(accountId, out decimal bal) ? bal : 0m;
    }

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

    private sealed record CustomerTwoCashiersSeed(
        int User1Id, string User1Name, int Period1Id,
        int User2Id, string User2Name, int Period2Id,
        int CustomerId, int UnitId);

    private async Task<CustomerTwoCashiersSeed> SeedCustomerAndTwoCashiersAsync(decimal creditLimit)
    {
        return await ExecuteDbContextAsync(async db =>
        {
            var users = await db.Users.Where(u => u.IsActive).Take(2).ToListAsync();
            if (users.Count < 2)
            {
                var u2 = new User
                {
                    Username = $"cashierF_{Guid.NewGuid():N}"[..20],
                 //   FullName = "كاشير ثاني للائتمان",
                    PasswordHash = users[0].PasswordHash,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = users[0].UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = users[0].UserId
                };
                db.Users.Add(u2);
                await db.SaveChangesAsync();
                users.Add(u2);
            }

            var reg1 = await db.Registers.FirstAsync(r => r.IsActive);
            var reg2 = await db.Registers.FirstOrDefaultAsync(r => r.IsActive && r.LocationId == reg1.LocationId && r.RegisterId != reg1.RegisterId);
            if (reg2 == null)
            {
                reg2 = new Register
                {
                    RegisterName = $"جهازF-{Guid.NewGuid():N}"[..20],
                    LocationId = reg1.LocationId,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = users[0].UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = users[0].UserId
                };
                db.Registers.Add(reg2);
                await db.SaveChangesAsync();
            }

            var p1 = new Period { RegisterId = reg1.RegisterId, Name = "وردية ائتمان 1", StartDate = DateTime.UtcNow.AddHours(-1), OpenedByUserId = users[0].UserId, OpeningCashYer = 10_000m, IsClosed = false, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = users[0].UserId, LastModified = DateTime.UtcNow, UserModified = users[0].UserId };
            var p2 = new Period { RegisterId = reg2.RegisterId, Name = "وردية ائتمان 2", StartDate = DateTime.UtcNow.AddHours(-1), OpenedByUserId = users[1].UserId, OpeningCashYer = 10_000m, IsClosed = false, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = users[1].UserId, LastModified = DateTime.UtcNow, UserModified = users[1].UserId };
            db.Periods.AddRange(p1, p2);

            var customer = new Customer
            {
                Name = $"عميل ائتمان {Guid.NewGuid():N}"[..24],
                Phone = $"77{Random.Shared.Next(1000000, 9999999)}",
                DefaultCurrencyId = CurrencyConsts.YER,
                CreditLimit = creditLimit,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = users[0].UserId,
                LastModified = DateTime.UtcNow,
                UserModified = users[0].UserId
            };
            db.Customers.Add(customer);

            var cat = await db.Categories.FirstAsync(c => c.IsActive);
            var tax = await db.TaxClasses.FirstAsync(t => t.IsActive);
            var prod = new Product { Name = $"صنف ائتمان {Guid.NewGuid():N}"[..24], CategoryId = cat.CategoryId, TaxClassId = tax.TaxClassId, MinStockLevel = 1m, IsReturnable = true, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = users[0].UserId, LastModified = DateTime.UtcNow, UserModified = users[0].UserId };
            db.Products.Add(prod);
            await db.SaveChangesAsync();

            var unit = new ProductUnit { ProductId = prod.ProductId, UnitName = "حبة", Barcode = $"CRD-{Guid.NewGuid():N}"[..16], PiecesPerUnit = 1m, CurrencyId = CurrencyConsts.YER, SalePrice = 500m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = users[0].UserId, LastModified = DateTime.UtcNow, UserModified = users[0].UserId };
            db.ProductUnits.Add(unit);
            await db.SaveChangesAsync();

            db.ProductPriceHistories.Add(new ProductPriceHistory { UnitId = unit.UnitId, EffectivePrice = 500m, EffectiveCost = 300m, ChangeDate = DateTime.UtcNow.AddDays(-1), IsCurrent = true, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = users[0].UserId, LastModified = DateTime.UtcNow, UserModified = users[0].UserId });
            db.InventoryBalances.Add(new InventoryBalance { LocationId = reg1.LocationId, ProductId = prod.ProductId, Quantity = 100m, CreatedAt = DateTime.UtcNow, CreatedBy = users[0].UserId, LastModified = DateTime.UtcNow, UserModified = users[0].UserId });

            await db.SaveChangesAsync();
            return new CustomerTwoCashiersSeed(users[0].UserId, users[0].Username, p1.PeriodId, users[1].UserId, users[1].Username, p2.PeriodId, customer.CustomerId, unit.UnitId);
        });
    }

    #endregion
}