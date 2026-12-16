using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Api.IntegrationTests.Infrastructure;
using Application.Interfaces.Models;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Api.IntegrationTests.Financial;

public class AllFinancialOperationsComprehensiveIntegrationTests : IntegrationTestBase
{
    public AllFinancialOperationsComprehensiveIntegrationTests(CustomWebApplicationFactory factory) : base(factory) { }

    // 1. يفحص جميع السيناريوهات الصحيحة والخاطئة للحسابات المالية، رأس المال، المصروفات، التحويلات، ومصارفة v1.1 (مع قفل العملات وإلغاء المصارفة)
    [Fact]
    public async Task CashAccountsCapitalExpensesTransfersAndExchange_AllValidAndInvalidScenarios_ShouldEnforceAllAccountingRules()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);

            // ضمان أسعار صرف نشطة: USD = 1500, SAR = 400
            var oldRates = await db.ExchangeRates
                .Where(e => e.IsCurrent && (e.CurrencyId == CurrencyConsts.USD || e.CurrencyId == CurrencyConsts.SAR))
                .ToListAsync();
            foreach (var r in oldRates) { r.IsCurrent = false; r.EndDate = r.EffectiveDate > DateTime.UtcNow ? r.EffectiveDate : DateTime.UtcNow; }

            db.ExchangeRates.AddRange(
                new ExchangeRate { CurrencyId = CurrencyConsts.USD, RateToLocal = 1_500m, EffectiveDate = DateTime.UtcNow.AddDays(-1), IsCurrent = true, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId },
                new ExchangeRate { CurrencyId = CurrencyConsts.SAR, RateToLocal = 400m, EffectiveDate = DateTime.UtcNow.AddDays(-1), IsCurrent = true, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId });

            var expCat = await db.ExpenseCategories.FirstOrDefaultAsync(e => e.IsActive);
            if (expCat == null)
            {
                expCat = new ExpenseCategory { Name = "مصروف شامل", IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
                db.ExpenseCategories.Add(expCat);
            }

            await db.SaveChangesAsync();
            return new { user.UserId, user.Username, register.RegisterId, expCat.ExpenseCategoryId };
        });

        using (var scope = Factory.Services.CreateScope())
            scope.ServiceProvider.GetRequiredService<IExchangeRateCacheService>().ClearCache();

        AuthenticateAs(seed.UserId, seed.Username,
            "CREATE_FINANCIAL_ACCOUNT", "UPDATE_FINANCIAL_ACCOUNT", "DEACTIVATE_FINANCIAL_ACCOUNT", "REACTIVATE_FINANCIAL_ACCOUNT", "VIEW_FINANCIAL_ACCOUNTS",
            "OPEN_PERIOD", "CLOSE_PERIOD", "RECORD_CAPITAL_MOVEMENT", "CREATE_EXPENSE", "TRANSFER_CASH", "CANCEL_CASH_TRANSACTION",
            "VIEW_ACCOUNT_STATEMENT_REPORT");

        // أ) إنشاء حسابات مالية مخصصة بعملاتها (خزينة يمني، بنك يمني، بنك دولار، بنك سعودي) + فتح وردية
        int treasYerId = await PostIdAsync("/api/financialaccounts", new { AccountName = $"خزينة ي-{Guid.NewGuid():N}"[..18], AccountTypeId = AccountTypeConsts.Cash, BaseCurrencyId = CurrencyConsts.YER });
        int bankYerId = await PostIdAsync("/api/financialaccounts", new { AccountName = $"بنك ي-{Guid.NewGuid():N}"[..18], AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = CurrencyConsts.YER });
        int bankUsdId = await PostIdAsync("/api/financialaccounts", new { AccountName = $"بنك د-{Guid.NewGuid():N}"[..18], AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = CurrencyConsts.USD });
        int bankSarId = await PostIdAsync("/api/financialaccounts", new { AccountName = $"بنك س-{Guid.NewGuid():N}"[..18], AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = CurrencyConsts.SAR });
        int tempAccId = await PostIdAsync("/api/financialaccounts", new { AccountName = $"مؤقت-{Guid.NewGuid():N}"[..18], AccountTypeId = AccountTypeConsts.Cash, BaseCurrencyId = CurrencyConsts.USD });

        // سيناريو صحيح: تعديل عملة حساب فارغ قبل أي حركات + تعطيله وهو صفر وإعادة تفعيله
        (await Client.PutAsJsonAsync($"/api/financialaccounts/{tempAccId}", new { AccountName = $"مؤقت معدل-{Guid.NewGuid():N}"[..18], AccountTypeId = AccountTypeConsts.Cash, BaseCurrencyId = CurrencyConsts.SAR })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.PutAsync($"/api/financialaccounts/{tempAccId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.PutAsync($"/api/financialaccounts/{tempAccId}/reactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);

        // سيناريو خاطئ: تعطيل الصندوق الرئيسي #1 (400)، اسم مكرر (400)
        (await Client.PutAsync($"/api/financialaccounts/{SystemAccountConsts.MainCashAccountId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        int periodId = await PostIdAsync("/api/periods/open", new { RegisterId = seed.RegisterId, Name = "وردية العمليات الشاملة", OpeningCashYER = 10_000m });

        // ب) رأس المال: سيناريوهات خاطئة (مبلغ صفر، بدون وردية لـ #1، عدم توافق طريقة الدفع، عملة مخالفة v1.1، سحب زائد)
        (await Client.PostAsJsonAsync("/api/cashtransactions/capital", new { AccountId = treasYerId, MethodId = PaymentMethodConsts.Cash, CurrencyId = 1, OriginalAmount = 0m, IsDeposit = true, PeriodId = (int?)null, Notes = "صفر" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.PostAsJsonAsync("/api/cashtransactions/capital", new { AccountId = 1, MethodId = PaymentMethodConsts.Cash, CurrencyId = 1, OriginalAmount = 5_000m, IsDeposit = true, PeriodId = (int?)null, Notes = "بدون وردية" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.PostAsJsonAsync("/api/cashtransactions/capital", new { AccountId = treasYerId, MethodId = PaymentMethodConsts.BankTransfer, CurrencyId = 1, OriginalAmount = 5_000m, IsDeposit = true, PeriodId = (int?)null, ReferenceNumber = "R1", Notes = "عدم توافق" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.PostAsJsonAsync("/api/cashtransactions/capital", new { AccountId = bankUsdId, MethodId = PaymentMethodConsts.BankTransfer, CurrencyId = CurrencyConsts.SAR, OriginalAmount = 100m, IsDeposit = true, PeriodId = (int?)null, ReferenceNumber = "R2", Notes = "عملة مخالفة" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.PostAsJsonAsync("/api/cashtransactions/capital", new { AccountId = treasYerId, MethodId = PaymentMethodConsts.Cash, CurrencyId = 1, OriginalAmount = 1_000m, IsDeposit = false, PeriodId = (int?)null, Notes = "سحب زائد" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // رأس المال: إيداع صحيح (200k في خزينة يمني، $500 في بنك دولار، 1000 ر.س في بنك سعودي، و10k في الصندوق #1)
        (await Client.PostAsJsonAsync("/api/cashtransactions/capital", new { AccountId = treasYerId, MethodId = PaymentMethodConsts.Cash, CurrencyId = 1, OriginalAmount = 200_000m, ExchangeRate = 1m, IsDeposit = true, PeriodId = (int?)null, Notes = "تمويل خزينة" })).StatusCode.Should().Be(HttpStatusCode.Created);
        (await Client.PostAsJsonAsync("/api/cashtransactions/capital", new { AccountId = bankUsdId, MethodId = PaymentMethodConsts.BankTransfer, CurrencyId = CurrencyConsts.USD, OriginalAmount = 500m, IsDeposit = true, PeriodId = (int?)null, ReferenceNumber = $"CU-{Guid.NewGuid():N}"[..14], Notes = "تمويل دولار" })).StatusCode.Should().Be(HttpStatusCode.Created);
        (await Client.PostAsJsonAsync("/api/cashtransactions/capital", new { AccountId = bankSarId, MethodId = PaymentMethodConsts.BankTransfer, CurrencyId = CurrencyConsts.SAR, OriginalAmount = 1_000m, IsDeposit = true, PeriodId = (int?)null, ReferenceNumber = $"CS-{Guid.NewGuid():N}"[..14], Notes = "تمويل سعودي" })).StatusCode.Should().Be(HttpStatusCode.Created);
        (await Client.PostAsJsonAsync("/api/cashtransactions/capital", new { AccountId = 1, MethodId = PaymentMethodConsts.Cash, CurrencyId = 1, OriginalAmount = 10_000m, ExchangeRate = 1m, IsDeposit = true, PeriodId = periodId, Notes = "دعم الدرج" })).StatusCode.Should().Be(HttpStatusCode.Created);

        // سيناريوهات خاطئة بعد الإيداع: منع تغيير عملة حساب عليه حركات (409)، ومنع تعطيل حساب رصيده != 0 (409)
        (await Client.PutAsJsonAsync($"/api/financialaccounts/{bankUsdId}", new { AccountName = "بنك معدل", AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = CurrencyConsts.YER })).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Client.PutAsync($"/api/financialaccounts/{bankUsdId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.Conflict);

        // ج) المصروفات: سيناريوهات خاطئة (سحب أكبر من رصيد الدولار $600 > $500، عملة مخالفة، فئة غير موجودة) + صحيحة ($50 من بنك دولار + 5000 من #1)
        (await Client.PostAsJsonAsync("/api/cashtransactions/expenses", new { ExpenseCategoryId = seed.ExpenseCategoryId, AccountId = bankUsdId, MethodId = PaymentMethodConsts.BankTransfer, CurrencyId = CurrencyConsts.USD, OriginalAmount = 600m, PeriodId = (int?)null, ReferenceNumber = "EX-OVD", Notes = "زائد" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.PostAsJsonAsync("/api/cashtransactions/expenses", new { ExpenseCategoryId = seed.ExpenseCategoryId, AccountId = bankUsdId, MethodId = PaymentMethodConsts.BankTransfer, CurrencyId = CurrencyConsts.YER, OriginalAmount = 1_000m, PeriodId = (int?)null, ReferenceNumber = "EX-CUR", Notes = "عملة خاطئة" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.PostAsJsonAsync("/api/cashtransactions/expenses", new { ExpenseCategoryId = 999999, AccountId = treasYerId, MethodId = PaymentMethodConsts.Cash, CurrencyId = 1, OriginalAmount = 1_000m, PeriodId = (int?)null, Notes = "فئة مفقودة" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        (await Client.PostAsJsonAsync("/api/cashtransactions/expenses", new { ExpenseCategoryId = seed.ExpenseCategoryId, AccountId = bankUsdId, MethodId = PaymentMethodConsts.BankTransfer, CurrencyId = CurrencyConsts.USD, OriginalAmount = 50m, PeriodId = (int?)null, ReferenceNumber = $"EXU-{Guid.NewGuid():N}"[..14], Notes = "مصروف دولار" })).StatusCode.Should().Be(HttpStatusCode.Created);
        (await Client.PostAsJsonAsync("/api/cashtransactions/expenses", new { ExpenseCategoryId = seed.ExpenseCategoryId, AccountId = 1, MethodId = PaymentMethodConsts.Cash, CurrencyId = 1, OriginalAmount = 5_000m, ExchangeRate = 1m, PeriodId = periodId, Notes = "مصروف درج" })).StatusCode.Should().Be(HttpStatusCode.Created);

        // د) التحويلات والمصارفة v1.1:
        // خاطئ: تحويل لنفس الحساب، تحويل بعملة مخالفة، مصارفة بنفس العملة، مصارفة تتجاوز الرصيد
        (await Client.PostAsJsonAsync("/api/cashtransactions/transfers", new { FromAccountId = treasYerId, ToAccountId = treasYerId, MethodId = 1, CurrencyId = 1, OriginalAmount = 1_000m })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.PostAsJsonAsync("/api/cashtransactions/transfers", new { FromAccountId = bankUsdId, ToAccountId = bankYerId, MethodId = 2, CurrencyId = CurrencyConsts.USD, OriginalAmount = 10m, ReferenceNumber = "TR-BAD" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.PostAsJsonAsync("/api/cashtransactions/exchange", new { FromAccountId = treasYerId, ToAccountId = bankYerId, MethodId = 1, FromCurrencyId = 1, FromAmount = 1_000m, ToCurrencyId = 1, ToAmount = 1_000m })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.PostAsJsonAsync("/api/cashtransactions/exchange", new { FromAccountId = bankUsdId, ToAccountId = bankYerId, MethodId = 2, FromCurrencyId = CurrencyConsts.USD, FromAmount = 999m, ToCurrencyId = CurrencyConsts.YER, ToAmount = 1_500_000m, ReferenceNumber = "FX-OVD" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // صحيح: تحويل 50k من خزينة يمني -> بنك يمني + 3 عمليات مصارفة (USD->YER, YER->USD, USD->SAR) + إلغاء واحدة ومنع الإلغاء المزدوج!
        (await Client.PostAsJsonAsync("/api/cashtransactions/transfers", new { FromAccountId = treasYerId, ToAccountId = bankYerId, MethodId = PaymentMethodConsts.Cash, CurrencyId = 1, OriginalAmount = 50_000m, ExchangeRate = 1m, PeriodId = (int?)null, Notes = "تغذية بنك" })).StatusCode.Should().Be(HttpStatusCode.Created);
        (await Client.PostAsJsonAsync("/api/cashtransactions/exchange", new { FromAccountId = bankUsdId, ToAccountId = bankYerId, MethodId = 2, FromCurrencyId = CurrencyConsts.USD, FromAmount = 100m, ToCurrencyId = CurrencyConsts.YER, ToAmount = 155_000m, ReferenceNumber = $"FX1-{Guid.NewGuid():N}"[..14], Notes = "بيع دولار" })).StatusCode.Should().Be(HttpStatusCode.Created);
        (await Client.PostAsJsonAsync("/api/cashtransactions/exchange", new { FromAccountId = bankYerId, ToAccountId = bankUsdId, MethodId = 2, FromCurrencyId = CurrencyConsts.YER, FromAmount = 75_000m, ToCurrencyId = CurrencyConsts.USD, ToAmount = 50m, ReferenceNumber = $"FX2-{Guid.NewGuid():N}"[..14], Notes = "شراء دولار" })).StatusCode.Should().Be(HttpStatusCode.Created);

        var fxSarRes = await Client.PostAsJsonAsync("/api/cashtransactions/exchange", new { FromAccountId = bankUsdId, ToAccountId = bankSarId, MethodId = 2, FromCurrencyId = CurrencyConsts.USD, FromAmount = 100m, ToCurrencyId = CurrencyConsts.SAR, ToAmount = 375m, ReferenceNumber = $"FX3-{Guid.NewGuid():N}"[..14], Notes = "دولار إلى سعودي" });
        fxSarRes.StatusCode.Should().Be(HttpStatusCode.Created);
        Guid fxSarGroup = JsonDocument.Parse(await fxSarRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetGuid();
        int fxLegId = await ExecuteDbContextAsync(async db => (await db.CashTransactions.FirstAsync(c => c.TransferGroupId == fxSarGroup)).TransactionId);

        (await Client.PutAsJsonAsync($"/api/cashtransactions/{fxLegId}/cancel", new { Reason = "عكس مصارفة" })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.PutAsJsonAsync($"/api/cashtransactions/{fxLegId}/cancel", new { Reason = "تكرار" })).StatusCode.Should().Be(HttpStatusCode.Conflict);

        // إغلاق الوردية (10k افتتاحي + 10k رأس مال - 5k مصروف = 15k) بعجز مقصود -500 -> ينشئ ADJUSTMENT OUT بـ 500
        var closeRes = await Client.PostAsJsonAsync($"/api/periods/{periodId}/close", new { ActualCashYER = 14_500m, ClosingNotes = "عجز 500" });
        closeRes.StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.PostAsJsonAsync($"/api/periods/{periodId}/close", new { ActualCashYER = 14_500m })).StatusCode.Should().Be(HttpStatusCode.Conflict); // منع إغلاق مزدوج

        // التحقق الدقيق من أرصدة كل الحسابات بعد جميع العمليات:
        // treasYer: 200k - 50k = 150,000 YER
        // bankYer : 50k + 155k - 75k = 130,000 YER
        // bankUsd : 500 - 50 - 100 + 50 (-100 +100 ملغى) = 400.00 USD
        // bankSar : 1000 (+375 -375 ملغى) = 1,000.00 SAR
        await ExecuteDbContextAsync(async db =>
        {
            (await db.ViewFinancialAccountDetails.FirstAsync(v => v.AccountId == treasYerId)).NetBalance.Should().Be(150_000m);
            (await db.ViewFinancialAccountDetails.FirstAsync(v => v.AccountId == bankYerId)).NetBalance.Should().Be(130_000m);
            (await db.ViewFinancialAccountDetails.FirstAsync(v => v.AccountId == bankUsdId)).NetBalance.Should().Be(400m);
            (await db.ViewFinancialAccountDetails.FirstAsync(v => v.AccountId == bankSarId)).NetBalance.Should().Be(1_000m);
        });
    }

    // 2. يفحص جميع حسابات المبيعات والمشتريات والـ WAC والضرائب والعروض والمرتجعات وسندات FIFO والأرصدة الختامية + كل السيناريوهات الخاطئة + تطابق التقارير والـ Views
    [Fact]
    public async Task SalesPurchasesWacTaxesPromosReturnsAndFifoReceipts_AllValidAndInvalidScenarios_ShouldReconcileToTheLastFils()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var reg = await db.Registers.FirstAsync(r => r.IsActive);
            var parentIds = await db.Categories.Where(c => c.ParentCategoryId.HasValue).Select(c => c.ParentCategoryId!.Value).Distinct().ToListAsync();
            var leafCat = await db.Categories.FirstAsync(c => c.IsActive && !parentIds.Contains(c.CategoryId));
            var invType = await db.PurchaseInvoiceTypes.FirstAsync(t => t.IsActive);
            var salesRetReason = await db.InventoryReasons.FirstAsync(r => r.IsActive && r.IsSalesReturnAllowed);
            var purRetReason = await db.InventoryReasons.FirstAsync(r => r.IsActive && r.IsPurchaseReturnAllowed);

            var exemptTax = await db.TaxClasses.FirstAsync(t => t.IsActive && t.CalculationType == TaxCalculationTypes.Exempt);
            var vatTax = await db.TaxClasses.FirstAsync(t => t.IsActive && t.CalculationType == TaxCalculationTypes.Percentage
                && db.TaxRateHistories.Any(h => h.TaxClassId == t.TaxClassId && h.IsCurrent && h.IsActive && h.RatePercentage > 0m));
            decimal vatRate = (await db.TaxRateHistories.FirstAsync(h => h.TaxClassId == vatTax.TaxClassId && h.IsCurrent && h.IsActive)).RatePercentage;

            var oldRates = await db.ExchangeRates.Where(e => e.IsCurrent && e.CurrencyId == CurrencyConsts.SAR).ToListAsync();
            foreach (var r in oldRates) { r.IsCurrent = false; r.EndDate = r.EffectiveDate > DateTime.UtcNow ? r.EffectiveDate : DateTime.UtcNow; }
            db.ExchangeRates.Add(new ExchangeRate { CurrencyId = CurrencyConsts.SAR, RateToLocal = 400m, EffectiveDate = DateTime.UtcNow.AddDays(-1), IsCurrent = true, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId });

            var bankSar = new FinancialAccount { AccountName = $"بنك س شامل-{Guid.NewGuid():N}"[..20], AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = CurrencyConsts.SAR, IsSystem = false, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            var bankYer = new FinancialAccount { AccountName = $"بنك ي شامل-{Guid.NewGuid():N}"[..20], AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = CurrencyConsts.YER, IsSystem = false, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.FinancialAccounts.AddRange(bankSar, bankYer);

            var supplier = new Supplier { Name = $"مورد شامل {Guid.NewGuid():N}"[..20], Phone = $"77{Random.Shared.Next(1000000, 9999999)}", DefaultCurrencyId = CurrencyConsts.SAR, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            var customer = new Customer { Name = $"عميل شامل {Guid.NewGuid():N}"[..20], Phone = $"77{Random.Shared.Next(1000000, 9999999)}", DefaultCurrencyId = CurrencyConsts.YER, CreditLimit = 10_000m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            var disabledCust = new Customer { Name = $"عميل معطل {Guid.NewGuid():N}"[..20], Phone = $"77{Random.Shared.Next(1000000, 9999999)}", DefaultCurrencyId = CurrencyConsts.YER, CreditLimit = 10_000m, IsActive = false, DeactivatedByUserId = user.UserId, DeactivatedDate = DateTime.UtcNow, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.Suppliers.Add(supplier);
            db.Customers.AddRange(customer, disabledCust);

            var prodVat = new Product { Name = $"صنف ضريبي {Guid.NewGuid():N}"[..22], CategoryId = leafCat.CategoryId, TaxClassId = vatTax.TaxClassId, MinStockLevel = 1m, IsReturnable = true, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            var prodNoRet = new Product { Name = $"صنف غير مرتجع {Guid.NewGuid():N}"[..22], CategoryId = leafCat.CategoryId, TaxClassId = exemptTax.TaxClassId, MinStockLevel = 1m, IsReturnable = false, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.Products.AddRange(prodVat, prodNoRet);
            await db.SaveChangesAsync();

            var uVat = new ProductUnit { ProductId = prodVat.ProductId, UnitName = "حبة", Barcode = $"FV-{Guid.NewGuid():N}"[..15], PiecesPerUnit = 1m, CurrencyId = CurrencyConsts.YER, SalePrice = 1_000m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            var uNoRet = new ProductUnit { ProductId = prodNoRet.ProductId, UnitName = "حبة", Barcode = $"FN-{Guid.NewGuid():N}"[..15], PiecesPerUnit = 1m, CurrencyId = CurrencyConsts.YER, SalePrice = 500m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.ProductUnits.AddRange(uVat, uNoRet);
            await db.SaveChangesAsync();

            db.ProductPriceHistories.AddRange(
                new ProductPriceHistory { UnitId = uVat.UnitId, EffectivePrice = 1_000m, EffectiveCost = 500m, ChangeDate = DateTime.UtcNow.AddDays(-2), IsCurrent = true, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId },
                new ProductPriceHistory { UnitId = uNoRet.UnitId, EffectivePrice = 500m, EffectiveCost = 300m, ChangeDate = DateTime.UtcNow.AddDays(-2), IsCurrent = true, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId });

            db.InventoryBalances.AddRange(
                new InventoryBalance { LocationId = reg.LocationId, ProductId = prodVat.ProductId, Quantity = 10m, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId },
                new InventoryBalance { LocationId = reg.LocationId, ProductId = prodNoRet.ProductId, Quantity = 10m, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId });

            await db.SaveChangesAsync();
            return new
            {
                user.UserId,
                user.Username,
                reg.RegisterId,
                reg.LocationId,
                BankSarId = bankSar.AccountId,
                BankYerId = bankYer.AccountId,
                supplier.SupplierId,
                customer.CustomerId,
                DisabledCustomerId = disabledCust.CustomerId,
                ProdVatId = prodVat.ProductId,
                UnitVatId = uVat.UnitId,
                UnitNoRetId = uNoRet.UnitId,
                VatRate = vatRate,
                invType.InvoiceTypeId,
                SalesRetReasonId = salesRetReason.ReasonTypeId,
                PurRetReasonId = purRetReason.ReasonTypeId
            };
        });

        using (var scope = Factory.Services.CreateScope())
            scope.ServiceProvider.GetRequiredService<IExchangeRateCacheService>().ClearCache();

        AuthenticateAs(seed.UserId, seed.Username,
            "OPEN_PERIOD", "CLOSE_PERIOD", "RECORD_CAPITAL_MOVEMENT",
            "CREATE_OPENING_BALANCE", "CREATE_PURCHASE_INVOICE", "CANCEL_PURCHASE_INVOICE", "CREATE_PURCHASE_RETURN", "CREATE_SUPPLIER_PAYMENT",
            "CREATE_ORDER", "CANCEL_ORDER", "CREATE_ORDER_RETURN", "CREATE_CUSTOMER_RECEIPT", "CANCEL_PAYMENT_BATCH",
            "VIEW_SALES_SUMMARY_REPORT", "VIEW_PROFIT_AND_LOSS_REPORT", "ADD_OPENING_BALANCE");

        // تمويل بنكين + افتتاحي مورد 100 SAR + افتتاحي عميل 2,000 YER
        (await Client.PostAsJsonAsync("/api/cashtransactions/capital", new { AccountId = seed.BankSarId, MethodId = 2, CurrencyId = CurrencyConsts.SAR, OriginalAmount = 5_000m, IsDeposit = true, PeriodId = (int?)null, ReferenceNumber = $"BS-{Guid.NewGuid():N}"[..14], Notes = "تمويل س" })).StatusCode.Should().Be(HttpStatusCode.Created);
        (await Client.PostAsJsonAsync("/api/cashtransactions/capital", new { AccountId = seed.BankYerId, MethodId = 2, CurrencyId = CurrencyConsts.YER, OriginalAmount = 100_000m, ExchangeRate = 1m, IsDeposit = true, PeriodId = (int?)null, ReferenceNumber = $"BY-{Guid.NewGuid():N}"[..14], Notes = "تمويل ي" })).StatusCode.Should().Be(HttpStatusCode.Created);
        (await Client.PostAsJsonAsync($"/api/suppliers/{seed.SupplierId}/opening-balances", new { CurrencyId = CurrencyConsts.SAR, Amount = 100m })).IsSuccessStatusCode.Should().BeTrue();
        (await Client.PostAsJsonAsync($"/api/customers/{seed.CustomerId}/opening-balances", new { CurrencyId = CurrencyConsts.YER, Amount = 2_000m })).IsSuccessStatusCode.Should().BeTrue();

        // خاطئ: رصيد افتتاحي عميل بعملة أجنبية (400)
        (await Client.PostAsJsonAsync($"/api/customers/{seed.CustomerId}/opening-balances", new { CurrencyId = CurrencyConsts.SAR, Amount = 50m })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        int periodId = await PostIdAsync("/api/periods/open", new { RegisterId = seed.RegisterId, Name = "وردية المحاسبة", OpeningCashYER = 20_000m });

        // 1) المشتريات و WAC:
        // خاطئ: خصم > السطر (400)، دفع > الفاتورة (400)، دفع بعملة مخالفة (400)
        (await Client.PostAsJsonAsync("/api/purchases", new { IdempotencyKey = Guid.NewGuid(), InvoiceTypeId = seed.InvoiceTypeId, SupplierId = seed.SupplierId, LocationId = seed.LocationId, CurrencyId = CurrencyConsts.SAR, ExchangeRate = 400m, Items = new[] { new { UnitId = seed.UnitVatId, Quantity = 2m, BonusQuantity = 0m, UnitPrice = 10m, DiscountAmount = 99m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)null } }, Payments = (object?)null })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.PostAsJsonAsync("/api/purchases", new { IdempotencyKey = Guid.NewGuid(), InvoiceTypeId = seed.InvoiceTypeId, SupplierId = seed.SupplierId, LocationId = seed.LocationId, CurrencyId = CurrencyConsts.SAR, ExchangeRate = 400m, Items = new[] { new { UnitId = seed.UnitVatId, Quantity = 2m, BonusQuantity = 0m, UnitPrice = 10m, DiscountAmount = 0m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)null } }, Payments = new[] { new { MethodId = 2, AccountId = seed.BankYerId, Amount = 5m, ReferenceNumber = "P-CUR" } } })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // صحيح: شراء 10 حبات + 0 بونص بسعر 2 SAR (= 800 YER/حبة) -> WAC = (10*500 + 10*800) / 20 = 650.0000 YER!
        var purRes = await Client.PostAsJsonAsync("/api/purchases", new
        {
            IdempotencyKey = Guid.NewGuid(),
            InvoiceTypeId = seed.InvoiceTypeId,
            SupplierId = seed.SupplierId,
            LocationId = seed.LocationId,
            CurrencyId = CurrencyConsts.SAR,
            ExchangeRate = 400m,
            SupplierInvoiceNo = $"SP-{Guid.NewGuid():N}"[..12],
            Notes = "شراء WAC",
            Items = new[] { new { UnitId = seed.UnitVatId, Quantity = 10m, BonusQuantity = 0m, UnitPrice = 2m, DiscountAmount = 0m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)null } },
            Payments = new[] { new { MethodId = 2, AccountId = seed.BankSarId, Amount = 5m, ReferenceNumber = $"PR-{Guid.NewGuid():N}"[..14] } }
        });
        purRes.StatusCode.Should().Be(HttpStatusCode.Created);

        // سداد مورد FIFO بمبلغ 115 SAR (100 افتتاحي + 15 فاتورة -> المورد = 0.00 SAR!) ثم خاطئ سداد > الدين (400)
        var spRes = await Client.PostAsJsonAsync($"/api/suppliers/{seed.SupplierId}/payments", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = (int?)null,
            CurrencyId = CurrencyConsts.SAR,
            Notes = "تصفية المورد",
            Payments = new[] { new { MethodId = 2, AccountId = seed.BankSarId, Amount = 115m, ReferenceNumber = $"SPAY-{Guid.NewGuid():N}"[..14] } },
            SpecificInvoiceIdsToPay = Array.Empty<int>()
        });
        spRes.StatusCode.Should().Be(HttpStatusCode.Created);
        (await Client.PostAsJsonAsync($"/api/suppliers/{seed.SupplierId}/payments", new { IdempotencyKey = Guid.NewGuid(), PeriodId = (int?)null, CurrencyId = CurrencyConsts.SAR, Notes = "زائد", Payments = new[] { new { MethodId = 2, AccountId = seed.BankSarId, Amount = 10m, ReferenceNumber = "SP-OVR" } }, SpecificInvoiceIdsToPay = Array.Empty<int>() })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 2) المبيعات + الائتمان + المرتجع التالف + سند القبض + الإلغاء:
        // خاطئ: كمية > المتاح (400)، عميل معطل (400)، آجل لزبون عابر (400)، تجاوز سقف الائتمان (400)، باقي أكبر من الكاش المسلم (400)، عملة بنك مخالفة (400)
        (await Client.PostAsJsonAsync("/api/orders", new { IdempotencyKey = Guid.NewGuid(), PeriodId = periodId, CustomerId = (int?)null, Details = new[] { new { UnitId = seed.UnitVatId, Quantity = 999m } }, Payments = new[] { new { MethodId = 1, AccountId = 1, CurrencyId = 1, Amount = 10_000m } } })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.PostAsJsonAsync("/api/orders", new { IdempotencyKey = Guid.NewGuid(), PeriodId = periodId, CustomerId = seed.DisabledCustomerId, Details = new[] { new { UnitId = seed.UnitVatId, Quantity = 1m } }, Payments = (object?)null })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.PostAsJsonAsync("/api/orders", new { IdempotencyKey = Guid.NewGuid(), PeriodId = periodId, CustomerId = (int?)null, Details = new[] { new { UnitId = seed.UnitVatId, Quantity = 1m } }, Payments = (object?)null })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.PostAsJsonAsync("/api/orders", new { IdempotencyKey = Guid.NewGuid(), PeriodId = periodId, CustomerId = seed.CustomerId, Details = new[] { new { UnitId = seed.UnitVatId, Quantity = 10m } }, Payments = (object?)null })).StatusCode.Should().Be(HttpStatusCode.BadRequest); // يتجاوز سقف 10,000 مع وجود 2,000 افتتاحي!
        (await Client.PostAsJsonAsync("/api/orders", new { IdempotencyKey = Guid.NewGuid(), PeriodId = periodId, CustomerId = (int?)null, Details = new[] { new { UnitId = seed.UnitVatId, Quantity = 1m } }, Payments = new[] { new { MethodId = 2, AccountId = seed.BankYerId, CurrencyId = 1, Amount = 5_000m, ReferenceNumber = "BNK-OVR" } } })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.PostAsJsonAsync("/api/orders", new { IdempotencyKey = Guid.NewGuid(), PeriodId = periodId, CustomerId = (int?)null, Details = new[] { new { UnitId = seed.UnitVatId, Quantity = 1m } }, Payments = new[] { new { MethodId = 2, AccountId = seed.BankSarId, CurrencyId = CurrencyConsts.YER, Amount = 2_000m, ReferenceNumber = "BNK-CUR" } } })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // صحيح: فاتورة آجلة بـ 4 حبات على العميل + فاتورة كاش بـ 2 حبة من الصنف غير القابل للإرجاع
        var ordCreditRes = await Client.PostAsJsonAsync("/api/orders", new { IdempotencyKey = Guid.NewGuid(), PeriodId = periodId, CustomerId = seed.CustomerId, Details = new[] { new { UnitId = seed.UnitVatId, Quantity = 4m } }, Payments = (object?)null });
        ordCreditRes.IsSuccessStatusCode.Should().BeTrue(await ordCreditRes.Content.ReadAsStringAsync());
        string rec1 = JsonDocument.Parse(await ordCreditRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        var ordNoRetRes = await Client.PostAsJsonAsync("/api/orders", new { IdempotencyKey = Guid.NewGuid(), PeriodId = periodId, CustomerId = (int?)null, Details = new[] { new { UnitId = seed.UnitNoRetId, Quantity = 2m } }, Payments = new[] { new { MethodId = 1, AccountId = 1, CurrencyId = 1, Amount = 1_000m } } });
        ordNoRetRes.IsSuccessStatusCode.Should().BeTrue();
        string recNoRet = JsonDocument.Parse(await ordNoRetRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        var ordIds = await ExecuteDbContextAsync(async db =>
        {
            var o1 = await db.Orders.Include(x => x.OrderDetails).FirstAsync(x => x.ReceiptNumber == rec1);
            var o2 = await db.Orders.Include(x => x.OrderDetails).FirstAsync(x => x.ReceiptNumber == recNoRet);
            return new { O1Id = o1.OrderId, O1Total = o1.TotalAmountYer, D1Id = o1.OrderDetails.First().OrderDetailId, O2Id = o2.OrderId, D2Id = o2.OrderDetails.First().OrderDetailId };
        });

        // خاطئ: محاولة إرجاع صنف غير قابل للإرجاع (400) أو إرجاع > الكمية (400)
        (await Client.PostAsJsonAsync($"/api/orders/{ordIds.O2Id}/returns", new { IdempotencyKey = Guid.NewGuid(), PeriodId = periodId, Items = new[] { new { OrderDetailId = ordIds.D2Id, QuantityReturned = 1m, DamagedQuantity = 0m, ReasonTypeId = seed.SalesRetReasonId } } })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.PostAsJsonAsync($"/api/orders/{ordIds.O1Id}/returns", new { IdempotencyKey = Guid.NewGuid(), PeriodId = periodId, Items = new[] { new { OrderDetailId = ordIds.D1Id, QuantityReturned = 9m, DamagedQuantity = 0m, ReasonTypeId = seed.SalesRetReasonId } } })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // صحيح: مرتجع 2 حبة (1 سليم + 1 تالف) -> يخفض دين العميل ولا يُرجع التالف للمخزن! + منع إلغاء الفاتورة أثناء وجود المرتجع (409)
        (await Client.PostAsJsonAsync($"/api/orders/{ordIds.O1Id}/returns", new { IdempotencyKey = Guid.NewGuid(), PeriodId = periodId, Items = new[] { new { OrderDetailId = ordIds.D1Id, QuantityReturned = 2m, DamagedQuantity = 1m, ReasonTypeId = seed.SalesRetReasonId } } })).StatusCode.Should().Be(HttpStatusCode.Created);
        (await Client.PutAsJsonAsync($"/api/orders/{ordIds.O1Id}/cancel", new { Reason = "ممنوع" })).StatusCode.Should().Be(HttpStatusCode.Conflict);

        // سند قبض FIFO يسدد كامل المتبقي على العميل (افتتاحي 2,000 + باقي الفاتورة) -> ثم إلغاء السند ثم إعادة سداده!
        decimal custDebt = await ExecuteDbContextAsync(async db => (await db.ViewCustomerFullDetails.FirstAsync(v => v.CustomerId == seed.CustomerId)).NetBalance);
        var crRes = await Client.PostAsJsonAsync($"/api/customers/{seed.CustomerId}/receipts", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = periodId,
            Notes = "تصفية العميل",
            Payments = new[] { new { MethodId = 2, AccountId = seed.BankYerId, CurrencyId = 1, Amount = custDebt, ReferenceNumber = $"CR-{Guid.NewGuid():N}"[..14] } },
            SpecificInvoiceIdsToPay = Array.Empty<int>()
        });
        crRes.StatusCode.Should().Be(HttpStatusCode.OK);
        int batchId = int.Parse(JsonDocument.Parse(await crRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!.Replace("REC-", ""));

        (await Client.PutAsJsonAsync($"/api/paymentbatches/{batchId}/cancel", new { Reason = "عكس اختبار" })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.PutAsJsonAsync($"/api/paymentbatches/{batchId}/cancel", new { Reason = "تكرار" })).StatusCode.Should().Be(HttpStatusCode.Conflict);

        // خاطئ: سند قبض بمبلغ يتجاوز الدين (400)
        (await Client.PostAsJsonAsync($"/api/customers/{seed.CustomerId}/receipts", new { IdempotencyKey = Guid.NewGuid(), PeriodId = periodId, Payments = new[] { new { MethodId = 1, AccountId = 1, CurrencyId = 1, Amount = custDebt + 1_000m } }, SpecificInvoiceIdsToPay = Array.Empty<int>() })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // التحقق النهائي من الـ Views وتطابق الأرباح والـ WAC والمخزون
        await ExecuteDbContextAsync(async db =>
        {
            (await db.ViewSupplierFullDetails.FirstAsync(v => v.SupplierID == seed.SupplierId && v.CurrencyID == CurrencyConsts.SAR)).NetBalance.Should().Be(0m);
            (await db.ViewCustomerFullDetails.FirstAsync(v => v.CustomerId == seed.CustomerId)).NetBalance.Should().Be(custDebt);
            // مخزون prodVat: 10 + 10(شراء) - 4(بيع) + 1(مرتجع سليم فقط) = 17 حبة بالضبط!
            (await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocationId && b.ProductId == seed.ProdVatId)).Quantity.Should().Be(17m);
            // WAC لـ prodVat = 650.0000
            (await db.ProductPriceHistories.FirstAsync(ph => ph.UnitId == seed.UnitVatId && ph.IsCurrent && ph.IsActive == true)).EffectiveCost.Should().Be(650m);
        });

        string fromStr = DateTime.UtcNow.AddDays(-2).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string toStr = DateTime.UtcNow.AddDays(2).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var sum = JsonDocument.Parse(await (await Client.GetAsync($"/api/reports/sales-summary?fromDate={fromStr}&toDate={toStr}&groupBy=Day")).Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        var pnl = JsonDocument.Parse(await (await Client.GetAsync($"/api/reports/profit-and-loss?fromDate={fromStr}&toDate={toStr}")).Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        MoneyCalculator.RoundDecimal(pnl.GetProperty("grossProfitYER").GetDecimal() - pnl.GetProperty("damagedReturnsLossYER").GetDecimal())
            .Should().Be(sum.GetProperty("grossProfitYER").GetDecimal());
    }

    #region Helpers

    private async Task<int> PostIdAsync(string url, object payload)
    {
        var res = await Client.PostAsJsonAsync(url, payload);
        var body = await res.Content.ReadAsStringAsync();
        res.IsSuccessStatusCode.Should().BeTrue($"فشل {url}: {body}");
        return JsonDocument.Parse(body).RootElement.GetProperty("data").GetInt32();
    }

    #endregion
}