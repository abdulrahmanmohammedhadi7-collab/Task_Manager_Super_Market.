using System.Globalization;
using System.Net;
using System.Text.Json;
using Api.IntegrationTests.Infrastructure;
using Application.Interfaces.Models;
using Application.Interfaces.Services;
using Domain.Constants;
using FluentAssertions;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Api.IntegrationTests.Simulation;

/// <summary>
/// المدقق المحاسبي الآلي المستقل: يتحقق من القوانين المحاسبية والمخزنية الـ 7 الصارمة
/// مباشرة على SQL Server + الـ Views + تقارير الـ API دون السماح بفارق 0.01 ريال أو 0.001 حبة!
/// </summary>
public static class AccountingAuditor
{
    public static async Task VerifyAllInvariantsAsync(
        CustomWebApplicationFactory factory,
        SimulationWorld world,
        string stageName,
        bool checkClosedPeriodsAndReports)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var dateTime = scope.ServiceProvider.GetRequiredService<IDateTimeProvider>();

        // =========================================================================
        // ⚖️ القانون 1: ميزان المخزون (InventoryBalances == SUM(InventoryLogs) و >= 0 دائماً)
        // =========================================================================
        var allBalances = await db.InventoryBalances.AsNoTracking().ToListAsync();
        allBalances.Should().OnlyContain(b => b.Quantity >= 0m, $"[{stageName}] يُمنع وجود أي رصيد مخزني سالب!");

        var logSumsByLocProd = await db.InventoryLogs
            .AsNoTracking()
            .Where(l => l.IsActive)
            .GroupBy(l => new { l.LocationId, l.Unit.ProductId })
            .Select(g => new { g.Key.LocationId, g.Key.ProductId, SumQty = g.Sum(x => x.ChangeQuantity) })
            .ToListAsync();

        var logMap = logSumsByLocProd.ToDictionary(x => (x.LocationId, x.ProductId), x => Math.Round(x.SumQty, 3));

        foreach (var bal in allBalances)
        {
            logMap.TryGetValue((bal.LocationId, bal.ProductId), out decimal loggedQty);
            Math.Round(bal.Quantity, 3).Should().Be(loggedQty,
                $"[{stageName}] تعارض مخزني في الموقع {bal.LocationId} للمنتج {bal.ProductId}: الرصيد {bal.Quantity} != مجموع الحركات {loggedQty}");
        }

        // تطابق View_InventoryValuation مع مجموع أرصدة المواقع النشطة لمنتجات المحاكاة
        var simProductIds = world.Products.Select(p => p.ProductId).ToList();
        var activeLocIds = await db.Locations.AsNoTracking().Where(l => l.IsActive).Select(l => l.LocationId).ToListAsync();
        var valRows = await db.ViewInventoryValuations.AsNoTracking().Where(v => simProductIds.Contains(v.ProductId)).ToListAsync();

        foreach (var vr in valRows)
        {
            decimal expectedTotal = Math.Round(
                allBalances.Where(b => b.ProductId == vr.ProductId && activeLocIds.Contains(b.LocationId)).Sum(b => b.Quantity), 3);
            Math.Round(vr.TotalBaseQuantity, 3).Should().Be(expectedTotal,
                $"[{stageName}] View_InventoryValuation لا تطابق مجموع InventoryBalances للمنتج {vr.ProductId}");
        }

        // =========================================================================
        // ⚖️ القانون 2: ميزان الصناديق والبنوك (View_FinancialAccountDetails == SUM(IN - OUT) و >= 0)
        // =========================================================================
        var accViews = await db.ViewFinancialAccountDetails
             .AsNoTracking()
             .Where(v => v.AccountId == SystemAccountConsts.MainCashAccountId
                      || v.AccountId == world.BankAccountId
                      || v.AccountId == world.SarBankAccountId
                      || v.AccountId == world.TreasuryAccountId
                      || v.AccountId == world.CardAccountId)
             .ToListAsync();

        foreach (var av in accViews)
        {
            bool isYerAcc = av.BaseCurrencyId == CurrencyConsts.YER;
            decimal expectedNet = MoneyCalculator.RoundDecimal(
                await db.CashTransactions
                    .AsNoTracking()
                    .Where(ct => ct.IsActive && ct.AccountId == av.AccountId)
                    .SumAsync(ct => (decimal?)(ct.IsIncome
                        ? (isYerAcc ? ct.AmountYer : ct.OriginalAmount)
                        : -(isYerAcc ? ct.AmountYer : ct.OriginalAmount))) ?? 0m);

            av.NetBalance.Should().Be(expectedNet,
                $"[{stageName}] View_FinancialAccountDetails للحساب {av.AccountId} ({av.CurrencyCode}) لا تطابق مجموع CashTransactions!");

            if (av.AccountId == world.BankAccountId || av.AccountId == world.SarBankAccountId || av.AccountId == world.TreasuryAccountId)
                av.NetBalance.Should().BeGreaterThanOrEqualTo(0m, $"[{stageName}] سحب زائد غير مسموح على الحساب المشترك {av.AccountId}!");
        }

        // =========================================================================
        // ⚖️ القانون 3: ميزان الورديات المغلقة (ExpectedCashYer == Opening + صافي الدرج #1)
        // =========================================================================
        var closedPeriods = await db.Periods.AsNoTracking().Where(p => p.IsActive && p.IsClosed).ToListAsync();
        foreach (var cp in closedPeriods)
        {
            decimal drawerNetNonAdj = MoneyCalculator.RoundDecimal(
                await db.CashTransactions.AsNoTracking()
                    .Where(ct => ct.PeriodId == cp.PeriodId
                              && ct.AccountId == SystemAccountConsts.MainCashAccountId
                              && ct.IsActive
                              && ct.TransactionType != TransactionTypes.Adjustment)
                    .SumAsync(ct => (decimal?)(ct.IsIncome ? ct.AmountYer : -ct.AmountYer)) ?? 0m);

            decimal expected = MoneyCalculator.RoundDecimal(cp.OpeningCashYer + drawerNetNonAdj);
            cp.ExpectedCashYer.Should().Be(expected, $"[{stageName}] جرد الوردية المغلقة {cp.PeriodId} غير متطابق!");
            cp.DifferenceYer.Should().Be(MoneyCalculator.RoundDecimal((cp.ActualCashYer ?? 0m) - expected),
                $"[{stageName}] فرق الوردية المغلقة {cp.PeriodId} غير متطابق!");
        }

        // =========================================================================
        // ⚖️ القانون 4: ميزان العملاء + سقف الائتمان (View_CustomerFullDetails == Outstanding + RemainingOpening)
        // =========================================================================
        var custViews = await db.ViewCustomerFullDetails
            .AsNoTracking()
            .Where(v => world.CustomerIds.Contains(v.CustomerId))
            .ToListAsync();

        foreach (var cv in custViews)
        {
            decimal outstandingSum = MoneyCalculator.RoundDecimal(
                await db.View_CustomerOutstandingInvoices.AsNoTracking()
                    .Where(o => o.CustomerID == cv.CustomerId)
                    .SumAsync(o => (decimal?)o.RemainingDebtYER) ?? 0m);

            decimal expectedTotalDebt = MoneyCalculator.RoundDecimal(cv.RemainingOpeningBalance + outstandingSum);
            cv.NetBalance.Should().Be(expectedTotalDebt,
                $"[{stageName}] رصيد العميل {cv.CustomerId} في View_CustomerFullDetails ({cv.NetBalance}) != الافتتاحي المتبقي + الفواتير المعلقة ({expectedTotalDebt})!");

            if (cv.CustomerId == world.TightCreditCustomerId)
            {
                cv.NetBalance.Should().BeLessThanOrEqualTo(world.TightCreditLimit,
                    $"[{stageName}] العميل ذو السقف الضيق تجاوز سقف ائتمانه ({world.TightCreditLimit}) عند التزامن!");
            }
        }

        // =========================================================================
        // ⚖️ القانون 5: ميزان الموردين متعدد العملات (YER و SAR)
        // =========================================================================
        var suppIds = new[] { world.YerSupplierId, world.SarSupplierId };
        var suppViews = await db.ViewSupplierFullDetails
            .AsNoTracking()
            .Where(v => suppIds.Contains(v.SupplierID))
            .ToListAsync();

        foreach (var sv in suppViews)
        {
            decimal outstandingSum = MoneyCalculator.RoundDecimal(
                await db.ViewSupplierOutstandingInvoices.AsNoTracking()
                    .Where(i => i.SupplierID == sv.SupplierID && i.CurrencyID == sv.CurrencyID)
                    .SumAsync(i => (decimal?)i.RemainingDebtAmount) ?? 0m);

            decimal expectedDebt = MoneyCalculator.RoundDecimal(sv.RemainingOpeningBalance + outstandingSum);
            sv.NetBalance.Should().Be(expectedDebt,
                $"[{stageName}] رصيد المورد {sv.SupplierID} بعملة {sv.CurrencyCode} ({sv.NetBalance}) != الافتتاحي المتبقي + الفواتير المعلقة ({expectedDebt})!");
        }

        // =========================================================================
        // ⚖️ القانون 6: ميزان التحويلات الصفرية (المالية والمخزنية)
        // =========================================================================
        var cashTransferGroups = await db.CashTransactions
            .AsNoTracking()
            .Where(ct => ct.IsActive && ct.TransferGroupId.HasValue)
            .GroupBy(ct => ct.TransferGroupId!.Value)
            .Select(g => new { GroupId = g.Key, Net = g.Sum(ct => ct.IsIncome ? ct.AmountYer : -ct.AmountYer) })
            .ToListAsync();

        cashTransferGroups.Should().OnlyContain(g => g.Net == 0m, $"[{stageName}] يوجد تحويل مالي غير متوازن (IN != OUT)!");

        var activeTransferIds = await db.TransferOrders.AsNoTracking().Where(t => t.IsActive == true).Select(t => t.TransferId).ToListAsync();
        if (activeTransferIds.Count > 0)
        {
            var invTransferSums = await db.InventoryLogs
                .AsNoTracking()
                .Where(l => l.IsActive && l.TransferId.HasValue && activeTransferIds.Contains(l.TransferId.Value))
                .GroupBy(l => l.TransferId!.Value)
                .Select(g => new { TransferId = g.Key, Net = g.Sum(l => l.ChangeQuantity) })
                .ToListAsync();

            invTransferSums.Should().OnlyContain(g => g.Net == 0m, $"[{stageName}] يوجد تحويل مخزني غير متوازن (IN + OUT != 0)!");
        }

        if (!checkClosedPeriodsAndReports)
            return;

        // =========================================================================
        // ⚖️ القانون 7: مطابقة التقارير الـ 11 مع SQL Views ومع بعضها البعض!
        // =========================================================================
        string fromStr = dateTime.Today.AddDays(-5).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string toStr = dateTime.Today.AddDays(2).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        // أ) تطابق SalesSummary مع ProfitAndLoss (منع ازدواجية التالف 100%)
        var sumRes = await world.AdminClient.GetAsync($"/api/reports/sales-summary?fromDate={fromStr}&toDate={toStr}&groupBy=Day");
        sumRes.StatusCode.Should().Be(HttpStatusCode.OK, await sumRes.Content.ReadAsStringAsync());
        var sumData = JsonDocument.Parse(await sumRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");

        var pnlRes = await world.AdminClient.GetAsync($"/api/reports/profit-and-loss?fromDate={fromStr}&toDate={toStr}");
        pnlRes.StatusCode.Should().Be(HttpStatusCode.OK, await pnlRes.Content.ReadAsStringAsync());
        var pnlData = JsonDocument.Parse(await pnlRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");

        pnlData.GetProperty("netRevenueYER").GetDecimal().Should().Be(sumData.GetProperty("netSalesBeforeTaxYER").GetDecimal());
        decimal pnlGrossMinusDamage = MoneyCalculator.RoundDecimal(
            pnlData.GetProperty("grossProfitYER").GetDecimal() - pnlData.GetProperty("damagedReturnsLossYER").GetDecimal());
        pnlGrossMinusDamage.Should().Be(sumData.GetProperty("grossProfitYER").GetDecimal(),
            $"[{stageName}] تعارض بين مجمل ربح ملخص المبيعات وقائمة الدخل P&L!");

        // ب) تطابق SalesByProduct مع SalesByCategory
        var prodRes = await world.AdminClient.GetAsync($"/api/reports/sales-by-product?fromDate={fromStr}&toDate={toStr}&pageSize=100");
        var catRes = await world.AdminClient.GetAsync($"/api/reports/sales-by-category?fromDate={fromStr}&toDate={toStr}");
        prodRes.StatusCode.Should().Be(HttpStatusCode.OK);
        catRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var prodData = JsonDocument.Parse(await prodRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        var catData = JsonDocument.Parse(await catRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        catData.GetProperty("totalNetSalesBeforeTaxYER").GetDecimal().Should().Be(prodData.GetProperty("totalNetSalesBeforeTaxYER").GetDecimal());
        catData.GetProperty("totalGrossProfitYER").GetDecimal().Should().Be(prodData.GetProperty("totalGrossProfitYER").GetDecimal());

        // ج) تطابق كشف حساب كل عميل مع View_CustomerFullDetails
        foreach (var cv in custViews)
        {
            var csRes = await world.AdminClient.GetAsync($"/api/reports/customer-statement?customerId={cv.CustomerId}&fromDate={fromStr}&toDate={toStr}");
            csRes.StatusCode.Should().Be(HttpStatusCode.OK, await csRes.Content.ReadAsStringAsync());
            decimal stmtClosing = JsonDocument.Parse(await csRes.Content.ReadAsStringAsync()).RootElement
                .GetProperty("data").GetProperty("closingBalanceYER").GetDecimal();
            stmtClosing.Should().Be(cv.NetBalance, $"[{stageName}] كشف حساب العميل {cv.CustomerId} لا يطابق View_CustomerFullDetails!");
        }

        // د) تطابق كشف حساب كل مورد (باليمني وبالسعودي) مع View_SupplierFullDetails
        foreach (var sv in suppViews)
        {
            var ssRes = await world.AdminClient.GetAsync($"/api/reports/supplier-statement?supplierId={sv.SupplierID}&currencyId={sv.CurrencyID}&fromDate={fromStr}&toDate={toStr}");
            ssRes.StatusCode.Should().Be(HttpStatusCode.OK, await ssRes.Content.ReadAsStringAsync());
            decimal stmtClosing = JsonDocument.Parse(await ssRes.Content.ReadAsStringAsync()).RootElement
                .GetProperty("data").GetProperty("closingBalance").GetDecimal();
            stmtClosing.Should().Be(sv.NetBalance, $"[{stageName}] كشف حساب المورد {sv.SupplierID} ({sv.CurrencyCode}) لا يطابق View_SupplierFullDetails!");
        }

        // هـ) تطابق كشف حركة كل حساب مالي مع View_FinancialAccountDetails
        foreach (var av in accViews)
        {
            var asRes = await world.AdminClient.GetAsync($"/api/reports/account-statement?accountId={av.AccountId}&fromDate={fromStr}&toDate={toStr}");
            asRes.StatusCode.Should().Be(HttpStatusCode.OK, await asRes.Content.ReadAsStringAsync());
            decimal stmtClose = JsonDocument.Parse(await asRes.Content.ReadAsStringAsync()).RootElement
                  .GetProperty("data").GetProperty("closingBalanceInAccountCurrency").GetDecimal();
            stmtClose.Should().Be(av.NetBalance, $"[{stageName}] كشف حركة الحساب {av.AccountId} لا يطابق View_FinancialAccountDetails!");
        }
    }
}