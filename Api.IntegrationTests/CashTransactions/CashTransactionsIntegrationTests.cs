using Api.IntegrationTests.Infrastructure;
using Application.Interfaces.Persistence;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Api.IntegrationTests.CashTransactions;

public class CashTransactionsIntegrationTests : IntegrationTestBase
{
    public CashTransactionsIntegrationTests(CustomWebApplicationFactory factory) : base(factory) { }

    // رحلة الصندوق الكاملة: إيداع رأس مال -> مصروف -> تحويل مالي (طرفان) -> إلغاء التحويل (يعطل الطرفين معاً) -> إغلاق الوردية -> منع إلغاء المصروف بعد الإغلاق (409)
    [Fact]
    public async Task CashTransactions_CapitalExpenseTransferCancelAndClosePeriod_ShouldWorkEndToEndOnSql()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);

            var bankAcc = await db.FinancialAccounts.FirstOrDefaultAsync(a => a.IsActive && a.AccountTypeId == AccountTypeConsts.Bank);
            if (bankAcc == null)
            {
                bankAcc = new FinancialAccount
                {
                    AccountName = $"بنك خزينة {Guid.NewGuid():N}"[..20],
                    AccountTypeId = AccountTypeConsts.Bank,
                    BaseCurrencyId = 1,
                    IsSystem = false,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = user.UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = user.UserId
                };
                db.FinancialAccounts.Add(bankAcc);
            }

            var expCat = await db.ExpenseCategories.FirstOrDefaultAsync(e => e.IsActive);
            if (expCat == null)
            {
                expCat = new ExpenseCategory
                {
                    Name = "مصروفات تشغيلية اختبارية",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = user.UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = user.UserId
                };
                db.ExpenseCategories.Add(expCat);
            }

            await db.SaveChangesAsync();
            return new { user.UserId, user.Username, register.RegisterId, BankAccountId = bankAcc.AccountId, expCat.ExpenseCategoryId };
        });

        AuthenticateAs(seed.UserId, seed.Username,
            "OPEN_PERIOD", "CLOSE_PERIOD", "RECORD_CAPITAL_MOVEMENT", "CREATE_EXPENSE",
            "TRANSFER_CASH", "CANCEL_CASH_TRANSACTION", "VIEW_CASH_TRANSACTIONS");

        // 1) فتح وردية برصيد افتتاحي 10,000
        var openRes = await Client.PostAsJsonAsync("/api/periods/open", new
        {
            RegisterId = seed.RegisterId,
            Name = "وردية حركات الصندوق",
            OpeningCashYER = 10_000m
        });
        openRes.StatusCode.Should().Be(HttpStatusCode.Created, await openRes.Content.ReadAsStringAsync());
        int periodId = JsonDocument.Parse(await openRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        // 2) إيداع رأس مال +50,000 في الدرج رقم 1
        var capRes = await Client.PostAsJsonAsync("/api/cashtransactions/capital", new
        {
            AccountId = SystemAccountConsts.MainCashAccountId,
            MethodId = PaymentMethodConsts.Cash,
            CurrencyId = CurrencyConsts.YER,
            OriginalAmount = 50_000m,
            ExchangeRate = 1m,
            IsDeposit = true,
            PeriodId = periodId,
            ReferenceNumber = (string?)null,
            Notes = "تمويل الصندوق"
        });
        capRes.StatusCode.Should().Be(HttpStatusCode.Created, await capRes.Content.ReadAsStringAsync());

        // 3) تسجيل مصروف -5,000 من الدرج رقم 1
        var expRes = await Client.PostAsJsonAsync("/api/cashtransactions/expenses", new
        {
            ExpenseCategoryId = seed.ExpenseCategoryId,
            AccountId = SystemAccountConsts.MainCashAccountId,
            MethodId = PaymentMethodConsts.Cash,
            CurrencyId = CurrencyConsts.YER,
            OriginalAmount = 5_000m,
            ExchangeRate = 1m,
            PeriodId = periodId,
            ReferenceNumber = (string?)null,
            Notes = "فاتورة كهرباء"
        });
        var expBody = await expRes.Content.ReadAsStringAsync();
        expRes.StatusCode.Should().Be(HttpStatusCode.Created, expBody);
        int expenseTxId = JsonDocument.Parse(expBody).RootElement.GetProperty("data").GetInt32();

        // 4) تحويل مالي -20,000 من الدرج رقم 1 إلى البنك -> ينشئ طرفين بنفس TransferGroupId
        var trfRes = await Client.PostAsJsonAsync("/api/cashtransactions/transfers", new
        {
            FromAccountId = SystemAccountConsts.MainCashAccountId,
            ToAccountId = seed.BankAccountId,
            MethodId = PaymentMethodConsts.Cash,
            CurrencyId = CurrencyConsts.YER,
            OriginalAmount = 20_000m,
            ExchangeRate = 1m,
            PeriodId = periodId,
            ReferenceNumber = (string?)null,
            Notes = "إيداع بالبنك"
        });
        var trfBody = await trfRes.Content.ReadAsStringAsync();
        trfRes.StatusCode.Should().Be(HttpStatusCode.Created, trfBody);
        Guid groupId = JsonDocument.Parse(trfBody).RootElement.GetProperty("data").GetGuid();

        int outLegId = await ExecuteDbContextAsync(async db =>
        {
            var legs = await db.CashTransactions.Where(c => c.TransferGroupId == groupId && c.IsActive).ToListAsync();
            legs.Should().HaveCount(2);
            return legs.First(l => l.CashFlowDirection == CashFlowDirections.Out).TransactionId;
        });

        // 5) إلغاء التحويل المالي -> يجب أن يتعطل الطرفان معاً (OUT + IN)
        var cancelTrfRes = await Client.PutAsJsonAsync($"/api/cashtransactions/{outLegId}/cancel", new { Reason = "خطأ مبلغ التحويل" });
        cancelTrfRes.StatusCode.Should().Be(HttpStatusCode.OK, await cancelTrfRes.Content.ReadAsStringAsync());

        await ExecuteDbContextAsync(async db =>
        {
            (await db.CashTransactions.AnyAsync(c => c.TransferGroupId == groupId && c.IsActive)).Should().BeFalse();
        });

        // 6) إغلاق الوردية: المتوقع = 10,000 + 50,000 - 5,000 = 55,000 (التحويل أُلغي فلا يُحسب!)
        var closeRes = await Client.PostAsJsonAsync($"/api/periods/{periodId}/close", new
        {
            ActualCashYER = 55_000m,
            ClosingNotes = "إغلاق مطابق"
        });
        var closeBody = await closeRes.Content.ReadAsStringAsync();
        closeRes.StatusCode.Should().Be(HttpStatusCode.OK, closeBody);
        var closeData = JsonDocument.Parse(closeBody).RootElement.GetProperty("data");
        closeData.GetProperty("expectedCashYER").GetDecimal().Should().Be(55_000m);
        closeData.GetProperty("differenceYER").GetDecimal().Should().Be(0m);

        // 7) منع إلغاء المصروف بعد إغلاق الوردية (409 Conflict) + فحص GET
        (await Client.PutAsJsonAsync($"/api/cashtransactions/{expenseTxId}/cancel", new { Reason = "بعد الإغلاق" })).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Client.GetAsync("/api/cashtransactions")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // 2. فحص الصلاحيات 403 على كل مسارات الصندوق والوردية (5 صلاحيات مالية + CLOSE_PERIOD)
    [Fact]
    public async Task CashTransactions_WithoutRequiredPermissions_ShouldReturn403ForbiddenForAllEndpoints()
    {
        // توكن حقيقي بصلاحية مختلفة تماماً (VIEW_ORDERS فقط)
        AuthenticateAs(1, "no_cash_perms", "VIEW_ORDERS");

        (await Client.GetAsync("/api/cashtransactions")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Client.PostAsJsonAsync("/api/cashtransactions/capital", new { AccountId = 1, MethodId = 1, CurrencyId = 1, OriginalAmount = 100m, IsDeposit = true, Notes = "test" })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Client.PostAsJsonAsync("/api/cashtransactions/expenses", new { ExpenseCategoryId = 1, AccountId = 1, MethodId = 1, CurrencyId = 1, OriginalAmount = 100m, Notes = "test" })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Client.PostAsJsonAsync("/api/cashtransactions/transfers", new { FromAccountId = 1, ToAccountId = 2, MethodId = 1, CurrencyId = 1, OriginalAmount = 100m })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Client.PutAsJsonAsync("/api/cashtransactions/1/cancel", new { Reason = "test" })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Client.PostAsJsonAsync("/api/periods/1/close", new { ActualCashYER = 0m })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // 3. فحص أرصدة الحسابين الفعلية عبر IFinancialAccountRepository: سحب رأس مال + مصروف وإلغاؤه + تحويل وإلغاؤه من الطرف IN + تحويل بين بنكين
    [Fact]
    public async Task CashBalances_Withdrawal_CancelExpense_TransferAndCancelFromInLeg_ShouldReflectExactBalancesInSql()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);

            var banks = await db.FinancialAccounts
                .Where(a => a.IsActive && a.AccountTypeId == AccountTypeConsts.Bank && a.BaseCurrencyId == CurrencyConsts.YER)
                .Take(2)
                .ToListAsync(); while (banks.Count < 2)
            {
                var b = new FinancialAccount { AccountName = $"بنك أرصدة {banks.Count + 1}-{Guid.NewGuid():N}"[..20], AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = 1, IsSystem = false, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
                db.FinancialAccounts.Add(b);
                await db.SaveChangesAsync();
                banks.Add(b);
            }

            var expCat = await db.ExpenseCategories.FirstOrDefaultAsync(e => e.IsActive)
                ?? db.ExpenseCategories.Add(new ExpenseCategory { Name = "مصروف أرصدة", IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId }).Entity;
            await db.SaveChangesAsync();

            return new { user.UserId, user.Username, register.RegisterId, Bank1Id = banks[0].AccountId, Bank2Id = banks[1].AccountId, expCat.ExpenseCategoryId };
        });

        AuthenticateAs(seed.UserId, seed.Username,
            "OPEN_PERIOD", "RECORD_CAPITAL_MOVEMENT", "CREATE_EXPENSE", "TRANSFER_CASH", "CANCEL_CASH_TRANSACTION");

        // فتح وردية برصيد افتتاحي 0 (للتدقيق المباشر عبر GetAccountBalancesAsync)
        var openRes = await Client.PostAsJsonAsync("/api/periods/open", new { RegisterId = seed.RegisterId, Name = "وردية الأرصدة", OpeningCashYER = 0m });
        int periodId = JsonDocument.Parse(await openRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        // 1) إيداع 100,000 في الدرج (1) + 500,000 في البنك 1
        (await Client.PostAsJsonAsync("/api/cashtransactions/capital", new { AccountId = 1, MethodId = 1, CurrencyId = 1, OriginalAmount = 100_000m, ExchangeRate = 1m, IsDeposit = true, PeriodId = periodId, Notes = "إيداع درج" })).StatusCode.Should().Be(HttpStatusCode.Created);
        (await Client.PostAsJsonAsync("/api/cashtransactions/capital", new { AccountId = seed.Bank1Id, MethodId = PaymentMethodConsts.BankTransfer, CurrencyId = 1, OriginalAmount = 500_000m, ExchangeRate = 1m, IsDeposit = true, PeriodId = (int?)null, ReferenceNumber = $"B1-{Guid.NewGuid():N}"[..12], Notes = "إيداع بنك" })).StatusCode.Should().Be(HttpStatusCode.Created);

        // 2) سحب رأس مال 10,000 من الدرج (يصير 90,000) + رفض سحب أكبر من الرصيد (200,000 -> 400)
        (await Client.PostAsJsonAsync("/api/cashtransactions/capital", new { AccountId = 1, MethodId = 1, CurrencyId = 1, OriginalAmount = 10_000m, ExchangeRate = 1m, IsDeposit = false, PeriodId = periodId, Notes = "سحب شخصي" })).StatusCode.Should().Be(HttpStatusCode.Created);
        (await Client.PostAsJsonAsync("/api/cashtransactions/capital", new { AccountId = 1, MethodId = 1, CurrencyId = 1, OriginalAmount = 200_000m, ExchangeRate = 1m, IsDeposit = false, PeriodId = periodId, Notes = "سحب زائد" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await GetAccountBalanceAsync(1)).Should().Be(90_000m);

        // 3) مصروف 5,000 من الدرج (يصير 85,000) -> ثم إلغاؤه (يعود 90,000) -> ثم محاولة إلغائه مرة ثانية (409) وإلغاء غير موجود (404)
        var expRes = await Client.PostAsJsonAsync("/api/cashtransactions/expenses", new { ExpenseCategoryId = seed.ExpenseCategoryId, AccountId = 1, MethodId = 1, CurrencyId = 1, OriginalAmount = 5_000m, ExchangeRate = 1m, PeriodId = periodId, Notes = "مصروف مؤقت" });
        int expId = JsonDocument.Parse(await expRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();
        (await GetAccountBalanceAsync(1)).Should().Be(85_000m);

        (await Client.PutAsJsonAsync($"/api/cashtransactions/{expId}/cancel", new { Reason = "خطأ" })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await GetAccountBalanceAsync(1)).Should().Be(90_000m); // عاد الرصيد تماماً!
        (await Client.PutAsJsonAsync($"/api/cashtransactions/{expId}/cancel", new { Reason = "تكرار" })).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Client.PutAsJsonAsync("/api/cashtransactions/999999/cancel", new { Reason = "مفقود" })).StatusCode.Should().Be(HttpStatusCode.NotFound);

        // 4) تحويل 20,000 من الدرج (90k -> 70k) إلى البنك 1 (500k -> 520k)، ثم إلغاؤه باستخدام الطرف IN -> يعود الدرج 90k والبنك 500k!
        var trfRes = await Client.PostAsJsonAsync("/api/cashtransactions/transfers", new { FromAccountId = 1, ToAccountId = seed.Bank1Id, MethodId = 1, CurrencyId = 1, OriginalAmount = 20_000m, ExchangeRate = 1m, PeriodId = periodId, Notes = "تحويل للبنك" });
        Guid groupId = JsonDocument.Parse(await trfRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetGuid();

        (await GetAccountBalanceAsync(1)).Should().Be(70_000m);
        (await GetAccountBalanceAsync(seed.Bank1Id)).Should().Be(520_000m);

        int inLegId = await ExecuteDbContextAsync(async db =>
            (await db.CashTransactions.FirstAsync(c => c.TransferGroupId == groupId && c.CashFlowDirection == CashFlowDirections.In)).TransactionId);

        (await Client.PutAsJsonAsync($"/api/cashtransactions/{inLegId}/cancel", new { Reason = "إلغاء من الطرف IN" })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await GetAccountBalanceAsync(1)).Should().Be(90_000m);
        (await GetAccountBalanceAsync(seed.Bank1Id)).Should().Be(500_000m);

        // 5) تحويل بين حسابين بنكيين بدون وردية (PeriodId = null) -> ينجح ويحدّث رصيد البنكين
        var bank2BankRes = await Client.PostAsJsonAsync("/api/cashtransactions/transfers", new { FromAccountId = seed.Bank1Id, ToAccountId = seed.Bank2Id, MethodId = PaymentMethodConsts.BankTransfer, CurrencyId = 1, OriginalAmount = 50_000m, ExchangeRate = 1m, PeriodId = (int?)null, ReferenceNumber = $"BB-{Guid.NewGuid():N}"[..12], Notes = "تحويل بنكي" });
        bank2BankRes.StatusCode.Should().Be(HttpStatusCode.Created, await bank2BankRes.Content.ReadAsStringAsync());
        (await GetAccountBalanceAsync(seed.Bank1Id)).Should().Be(450_000m);
        (await GetAccountBalanceAsync(seed.Bank2Id)).Should().Be(50_000m);
    }

    // 4. عملة أجنبية (حفظ السعر التاريخي بعد تغير الصرف) + إغلاق الوردية بعجز (-2,000) وفحص سند التسوية ورفض الإغلاق المكرر (409) والوردية غير الموجودة (404)
    [Fact]
    public async Task ForeignCurrencyImmutability_And_ClosePeriodWithShortage_ShouldCreateAdjustmentOutAndBlockReclose()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);
            var foreignCurrency = await db.Currencies.FirstAsync(c => c.IsActive && !c.IsBase);
            return new { user.UserId, user.Username, register.RegisterId, ForeignCurrencyId = foreignCurrency.CurrencyId };
        });

        AuthenticateAs(seed.UserId, seed.Username, "OPEN_PERIOD", "CLOSE_PERIOD", "RECORD_CAPITAL_MOVEMENT");

        // 1) فتح وردية برصيد افتتاحي 5,000
        var openRes = await Client.PostAsJsonAsync("/api/periods/open", new { RegisterId = seed.RegisterId, Name = "وردية العجز والعملة", OpeningCashYER = 5_000m });
        int periodId = JsonDocument.Parse(await openRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        // 2) إيداع 100 عملة أجنبية بسعر صرف 500 (= 50,000 يمني) -> المتوقع في الدرج = 55,000 يمني
        var depRes = await Client.PostAsJsonAsync("/api/cashtransactions/capital", new
        {
            AccountId = 1,
            MethodId = PaymentMethodConsts.Cash,
            CurrencyId = seed.ForeignCurrencyId,
            OriginalAmount = 100m,
            ExchangeRate = 500m,
            IsDeposit = true,
            PeriodId = periodId,
            Notes = "إيداع أجنبي"
        });
        depRes.StatusCode.Should().Be(HttpStatusCode.Created, await depRes.Content.ReadAsStringAsync());
        int txId = JsonDocument.Parse(await depRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        await ExecuteDbContextAsync(async db =>
        {
            var tx = await db.CashTransactions.FirstAsync(c => c.TransactionId == txId);
            tx.OriginalAmount.Should().Be(100m);
            tx.ExchangeRateUsed.Should().Be(500m);
            tx.AmountYer.Should().Be(50_000m);
        });

        // 3) إغلاق الوردية بمبلغ فعلي 53,000 بدلاً من 55,000 -> عجز -2,000 وسند تسوية ADJUSTMENT OUT بـ 2,000
        var closeRes = await Client.PostAsJsonAsync($"/api/periods/{periodId}/close", new
        {
            ActualCashYER = 53_000m,
            ClosingNotes = "عجز جرد 2000"
        });
        var closeBody = await closeRes.Content.ReadAsStringAsync();
        closeRes.StatusCode.Should().Be(HttpStatusCode.OK, closeBody);

        var data = JsonDocument.Parse(closeBody).RootElement.GetProperty("data");
        data.GetProperty("expectedCashYER").GetDecimal().Should().Be(55_000m);
        data.GetProperty("actualCashYER").GetDecimal().Should().Be(53_000m);
        data.GetProperty("differenceYER").GetDecimal().Should().Be(-2_000m);
        int adjTxId = data.GetProperty("adjustmentTransactionId").GetInt32();

        await ExecuteDbContextAsync(async db =>
        {
            // فحص العمود المحسوب DifferenceYER في جدول Periods وسند التسوية في CashTransactions
            var closedPeriod = await db.Periods.FirstAsync(p => p.PeriodId == periodId);
            closedPeriod.DifferenceYer.Should().Be(-2_000m);

            var adjTx = await db.CashTransactions.FirstAsync(c => c.TransactionId == adjTxId);
            adjTx.TransactionType.Should().Be(TransactionTypes.Adjustment);
            adjTx.CashFlowDirection.Should().Be(CashFlowDirections.Out);
            adjTx.IsIncome.Should().BeFalse();
            adjTx.AmountYer.Should().Be(2_000m);
        });

        // 4) رفض إغلاق نفس الوردية مرة ثانية (409) ورفض إغلاق وردية غير موجودة (404)
        (await Client.PostAsJsonAsync($"/api/periods/{periodId}/close", new { ActualCashYER = 53_000m })).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Client.PostAsJsonAsync("/api/periods/999999/close", new { ActualCashYER = 0m })).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private async Task<decimal> GetAccountBalanceAsync(int accountId)
    {
        using var scope = Factory.Services.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IFinancialAccountRepository>();
        var balances = await repo.GetAccountBalancesAsync(new[] { accountId });
        return balances.TryGetValue(accountId, out decimal bal) ? bal : 0m;
    }
}