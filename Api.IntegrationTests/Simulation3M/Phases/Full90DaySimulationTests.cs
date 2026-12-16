using Api.IntegrationTests.Simulation3M.Infrastructure;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Inferastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit.Abstractions;
using static Api.IntegrationTests.Simulation3M.Infrastructure.SimulationRegistry;

namespace Api.IntegrationTests.Simulation3M.Phases;

[Collection("IntegrationTests")]
[Trait("Category", "Sim3M")]
[Trait("Phase", "Full90Day")]
public class Full90DaySimulationTests : IClassFixture<SimulationWebApplicationFactory>
{
    private readonly SimulationWebApplicationFactory _factory;
    private readonly ITestOutputHelper _output;

    public Full90DaySimulationTests(
        SimulationWebApplicationFactory factory,
        ITestOutputHelper output)
    {
        _factory = factory;
        _output = output;
    }

    [Fact]
    public async Task Full90Day_V11_SuperMarketSimulation_900Shifts_10000Sales_1000Purchases_AndFullAudit()
    {
        var totalSw = Stopwatch.StartNew();
        GC.Collect();
        double memBeforeMb = GC.GetTotalMemory(true) / (1024.0 * 1024.0);

        const int seed = 20270101;
        var rng = new Random(seed);
        string tag = DateTime.UtcNow.ToString("HHmmss");

        int checksRun = 0, checksPassed = 0, checksFailed = 0;
        void Check(bool condition, string description)
        {
            Interlocked.Increment(ref checksRun);
            if (condition) Interlocked.Increment(ref checksPassed);
            else
            {
                Interlocked.Increment(ref checksFailed);
                throw new InvalidOperationException($"Check Failed: {description}");
            }
        }

        var bugs = new ConcurrentBag<BugRecord>();
        var warnings = new List<string>();
        var errors500 = new ConcurrentBag<string>();
        var salesLatency = new LatencyStats();
        var purchasesLatency = new LatencyStats();
        var exchangesLatency = new LatencyStats();

        var unsupportedFeatures = new List<string>
        {
            "تعديل سند قبض عميل / سند صرف مورد / مصروف / فاتورة بعد الإنشاء: غير مدعوم (النظام يتبع Immutable Ledger؛ التصحيح يتم بالإلغاء وعكس القيد وإعادة الإنشاء).",
            "سند قبض عميل غير مخصص / رصيد دائن مفتوح للعميل: غير مدعوم (CreateCustomerReceipt يرفض تجاوز NetBalance أو بقاء مبلغ غير مخصص).",
            "تقارير القيد المزدوج (القيود اليومية / دفتر الأستاذ / ميزان المراجعة / التدفقات النقدية) وتقرير المنتجات الراكدة: غير موجودة كجداول أو مسارات مستقلة؛ يتم التدقيق عبر CashTransactions + PaymentAllocations + InventoryLogs + الـ 6 Views + الـ 11 تقريراً."
        };

        // =========================================================================
        // PHASE 1: Database & Architecture Validation + Reset SuperMarketDB_Tests
        // =========================================================================
        await ResetDatabaseForClean90DayRunAsync();
        _factory.Clock.SetLocalTime(new DateTime(2027, 1, 1, 6, 30, 0));

        User sysAdmin;
        List<string> allPerms;
        Dictionary<string, int> permCodeToId;
        int branchLocId, warehouseLocId, invTypeId, salesRetReasonId, purRetReasonId, adjReasonId;
        int pctPromoTypeId, fixPromoTypeId, bogoPromoTypeId;
        var currByCode = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var expCatIds = new List<int>();
        var posRegisters = new List<int>();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // التحقق من قاعدة الاختبار فقط + RCSI + الحساب #1
            await using var conn = new SqlConnection(SimulationWebApplicationFactory.SimulationConnectionString);
            await conn.OpenAsync();
            await using (var cmd = new SqlCommand("SELECT DB_NAME(), is_read_committed_snapshot_on FROM sys.databases WHERE name = DB_NAME();", conn))
            await using (var rd = await cmd.ExecuteReaderAsync())
            {
                Check(await rd.ReadAsync(), "قراءة معلومات قاعدة البيانات");
                Check(rd.GetString(0) == "SuperMarketDB_Tests", "الاتصال بقاعدة الاختبار SuperMarketDB_Tests فقط");
                Check(rd.GetBoolean(1), "تفعيل READ_COMMITTED_SNAPSHOT ON");
            }

            sysAdmin = await db.Users.AsNoTracking().FirstAsync(u => u.IsActive);
            var permsList = await db.Permissions.AsNoTracking().Where(p => p.IsActive).ToListAsync();
            allPerms = permsList.Select(p => p.PermissionCode).ToList();
            permCodeToId = permsList.ToDictionary(p => p.PermissionCode, p => p.PermissionId, StringComparer.OrdinalIgnoreCase);

            // التحقق من العملات الست (YER, USD, SAR, AED, KWD, OMR)
            var neededCurrs = new[]
            {
                (Code: "YER", Name: "ريال يمني", Symbol: "ر.ي", IsBase: true),
                (Code: "USD", Name: "دولار أمريكي", Symbol: "$", IsBase: false),
                (Code: "SAR", Name: "ريال سعودي", Symbol: "ر.س", IsBase: false),
                (Code: "AED", Name: "درهم إماراتي", Symbol: "د.إ", IsBase: false),
                (Code: "KWD", Name: "دينار كويتي", Symbol: "د.ك", IsBase: false),
                (Code: "OMR", Name: "ريال عماني", Symbol: "ر.ع", IsBase: false)
            };
            foreach (var tc in neededCurrs)
            {
                var c = await db.Currencies.FirstOrDefaultAsync(x => x.CurrencyCode == tc.Code);
                if (c == null)
                {
                    c = new Currency { CurrencyCode = tc.Code, CurrencyName = tc.Name, Symbol = tc.Symbol, IsBase = tc.IsBase, IsActive = true, CreatedAt = _factory.Clock.Now, CreatedBy = sysAdmin.UserId, LastModified = _factory.Clock.Now, UserModified = sysAdmin.UserId };
                    db.Currencies.Add(c);
                    await db.SaveChangesAsync();
                }
                currByCode[tc.Code] = c.CurrencyId;
            }

            var branch = await db.Locations.FirstAsync(l => l.IsActive && l.LocationType == LocationTypes.Branch);
            branchLocId = branch.LocationId;

            var warehouse = new Location { LocationName = $"المخزن المركزي {tag}", LocationType = LocationTypes.Warehouse, IsActive = true, CreatedAt = _factory.Clock.Now, CreatedBy = sysAdmin.UserId, LastModified = _factory.Clock.Now, UserModified = sysAdmin.UserId };
            db.Locations.Add(warehouse);
            await db.SaveChangesAsync();
            warehouseLocId = warehouse.LocationId;

            // 5 أجهزة POS مستقلة
            var existingRegs = await db.Registers.Where(r => r.IsActive && r.LocationId == branchLocId).OrderBy(r => r.RegisterId).ToListAsync();
            posRegisters.AddRange(existingRegs.Take(5).Select(r => r.RegisterId));
            while (posRegisters.Count < 5)
            {
                var reg = new Register { RegisterName = $"نقطة بيع POS-0{posRegisters.Count + 1}-{tag}", LocationId = branchLocId, IsActive = true, CreatedAt = _factory.Clock.Now, CreatedBy = sysAdmin.UserId, LastModified = _factory.Clock.Now, UserModified = sysAdmin.UserId };
                db.Registers.Add(reg);
                await db.SaveChangesAsync();
                posRegisters.Add(reg.RegisterId);
            }

            // 20 فئة مصروفات
            foreach (var expName in ArabicRealisticCatalogData.ExpenseCategoryNames)
            {
                var ec = new ExpenseCategory { Name = expName, IsActive = true, CreatedAt = _factory.Clock.Now, CreatedBy = sysAdmin.UserId, LastModified = _factory.Clock.Now, UserModified = sysAdmin.UserId };
                db.ExpenseCategories.Add(ec);
                await db.SaveChangesAsync();
                expCatIds.Add(ec.ExpenseCategoryId);
            }

            invTypeId = (await db.PurchaseInvoiceTypes.AsNoTracking().FirstAsync(t => t.IsActive)).InvoiceTypeId;
            salesRetReasonId = (await db.InventoryReasons.AsNoTracking().FirstAsync(r => r.IsActive && r.IsSalesReturnAllowed)).ReasonTypeId;
            purRetReasonId = (await db.InventoryReasons.AsNoTracking().FirstAsync(r => r.IsActive && r.IsPurchaseReturnAllowed)).ReasonTypeId;
            adjReasonId = (await db.InventoryReasons.AsNoTracking().FirstAsync(r => r.IsActive && r.IsAdjustmentAllowed)).ReasonTypeId;
            pctPromoTypeId = (await db.PromoTypes.AsNoTracking().FirstAsync(p => p.TypeName == PromoTypes.PercentDiscount)).PromoTypeId;
            fixPromoTypeId = (await db.PromoTypes.AsNoTracking().FirstAsync(p => p.TypeName == PromoTypes.FixedDiscount)).PromoTypeId;
            bogoPromoTypeId = (await db.PromoTypes.AsNoTracking().FirstAsync(p => p.TypeName == PromoTypes.BOGO)).PromoTypeId;
        }

        using var adminClient = CreateTokenClient(sysAdmin.UserId, sysAdmin.Username, allPerms);

        // =========================================================================
        // PHASE 2: Master Data (100 Users / 3 Roles, 100 Customers, 100 Suppliers, 100 Categories, 5 Taxes, 1,000 Products, 100 Promos)
        // =========================================================================
        List<int> ResolvePerms(params string[] codes) =>
            codes.Where(permCodeToId.ContainsKey).Select(c => permCodeToId[c]).Distinct().ToList();

        int cashierRoleId = await PostAndExtractIdAsync(adminClient, "/api/roles", new
        {
            RoleName = $"Cashier_Sim_{tag}",
            PermissionIds = ResolvePerms(
                "OPEN_PERIOD", "CLOSE_PERIOD", "VIEW_OPEND_PERIOD", "VIEW_AVAILABLE_REGISTERS",
                "CREATE_ORDER", "CREATE_ORDER_RETURN", "VIEW_ORDERS", "VIEW_ORDER_DETAILS", "CREATE_CUSTOMER_RECEIPT",
                "VIEW_UNIT_BY_BARCODE", "VIEW_QUICK_ITEMS", "MANAGE_PRODUCTS_SEARCH", "VIEW_FINANCIAL_ACCOUNTS", "VIEW_ALL_CUSTOMERS", "CHANGE_PASSWORD")
        });

        int managerRoleId = await PostAndExtractIdAsync(adminClient, "/api/roles", new
        {
            RoleName = $"Manager_Sim_{tag}",
            PermissionIds = ResolvePerms(
                "CREATE_USER", "UPDATE_USER", "DEACTIVATE_USER", "REACTIVATE_USER", "VIEW_ALL_USERS",
                "CREATE_CATEGORY", "CREATE_PRODUCT", "UPDATE_PRODUCT", "CREATE_PROMOTION", "UPDATE_PROMOTION", "DEACTIVATE_PROMOTION", "REACTIVATE_PROMOTION",
                "CANCEL_ORDER", "CANCEL_ORDER_RETURN", "VIEW_ALL_ORDERS", "VIEW_ALL_PERIODS", "VIEW_PERIOD_BY_ID", "FORCE_CLOSE_PERIOD",
                "CREATE_PURCHASE_INVOICE", "CANCEL_PURCHASE_INVOICE", "CREATE_PURCHASE_RETURN", "CREATE_TRANSFER_ORDER", "ADJUST_INVENTORY_STOCK",
                "VIEW_SALES_SUMMARY_REPORT", "VIEW_SALES_BY_PRODUCT_REPORT", "VIEW_PROFIT_AND_LOSS_REPORT", "VIEW_CASHIER_VARIANCE_REPORT", "VIEW_AUDIT_REPORTS", "VIEW_INVENTORY_REPORTS")
        });

        int accountantRoleId = await PostAndExtractIdAsync(adminClient, "/api/roles", new
        {
            RoleName = $"Accountant_Sim_{tag}",
            PermissionIds = ResolvePerms(
                "CREATE_EXPENSE", "CANCEL_CASH_TRANSACTION", "TRANSFER_CASH", "RECORD_CAPITAL_MOVEMENT", "VIEW_CASH_TRANSACTIONS",
                "CREATE_CUSTOMER_RECEIPT", "CREATE_SUPPLIER_PAYMENT", "CANCEL_PAYMENT_BATCH", "VIEW_PAYMENT_BATCHES",
                "ADD_EXCHANGE_RATE", "CREATE_FINANCIAL_ACCOUNT", "VIEW_FINANCIAL_ACCOUNTS", "ADD_OPENING_BALANCE", "CREATE_OPENING_BALANCE",
                "VIEW_CUSTOMER_STATEMENT_REPORT", "VIEW_SUPPLIER_STATEMENT_REPORT", "VIEW_ACCOUNT_STATEMENT_REPORT", "VIEW_PROFIT_AND_LOSS_REPORT")
        });

        // إنشاء 100 مستخدم: 60 Cashier (5 معطلين) + 15 Manager (2 معطلين) + 25 Accountant (3 معطلين)
        const string userPass = "SimPos@2027!";
        var usersCreated = new ConcurrentBag<(int Index, int UserId, string Username, string RoleType, bool IsDisabled)>();

        await Parallel.ForEachAsync(
            Enumerable.Range(1, 100),
            new ParallelOptions { MaxDegreeOfParallelism = 6 },
            async (i, ct) =>
            {
                string roleType = i <= 60 ? "Cashier" : (i <= 75 ? "Manager" : "Accountant");
                int roleId = roleType == "Cashier" ? cashierRoleId : (roleType == "Manager" ? managerRoleId : accountantRoleId);
                bool shouldDisable = (i is >= 56 and <= 60) || (i is 74 or 75) || (i is >= 98 and <= 100);
                string uname = $"{roleType}_{tag}_{i:D3}";

                int uid = await PostAndExtractIdAsync(adminClient, "/api/users", new
                {
                    Username = uname,
                    Password = userPass,
                    RoleIds = new[] { roleId }
                });

                if (shouldDisable)
                {
                    var dRes = await adminClient.PutAsync($"/api/users/{uid}/deactivate", null, ct);
                    dRes.StatusCode.Should().Be(HttpStatusCode.OK);
                }

                usersCreated.Add((i, uid, uname, roleType, shouldDisable));
            });

        var allUsers = usersCreated.OrderBy(u => u.Index).ToList();
        Check(allUsers.Count == 100, "إنشاء 100 مستخدم");
        Check(allUsers.Count(u => u.IsDisabled) == 10, "تعطيل 10 مستخدمين");

        // تسجيل دخول حقيقي لأول 5 كاشيرات + مدير + محاسب + التحقق من رفض المستخدم المعطل ورفض تجاوز الصلاحيات
        async Task<HttpClient> LoginClientAsync(string username, string password)
        {
            using var anon = CreateAnonymousClient();
            var lRes = await anon.PostAsJsonAsync("/api/users/login", new { Username = username, Password = password });
            var body = await lRes.Content.ReadAsStringAsync();
            lRes.StatusCode.Should().Be(HttpStatusCode.OK, $"فشل دخول {username}: {body}");
            string tok = JsonDocument.Parse(body).RootElement.GetProperty("data").GetProperty("token").GetString()!;
            var cl = CreateAnonymousClient();
            cl.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tok);
            return cl;
        }

        // اختبار دخول معطل -> 403، واختبار بدون توكن -> 401
        var disabledUser = allUsers.First(u => u.IsDisabled);
        using (var anon = CreateAnonymousClient())
        {
            Check((await anon.PostAsJsonAsync("/api/users/login", new { Username = disabledUser.Username, Password = userPass })).StatusCode == HttpStatusCode.Forbidden, "منع المستخدم المعطل من تسجيل الدخول");
            Check((await anon.GetAsync("/api/orders")).StatusCode == HttpStatusCode.Unauthorized, "منع الوصول بدون JWT");
        }

        var activeCashiers5 = allUsers.Where(u => u.RoleType == "Cashier" && !u.IsDisabled).Take(5).ToList();
        var activeManager = allUsers.First(u => u.RoleType == "Manager" && !u.IsDisabled);
        var activeAccountant = allUsers.First(u => u.RoleType == "Accountant" && !u.IsDisabled);

        var posClients = new List<(int UserId, string Username, int RegisterId, HttpClient Client)>();
        for (int k = 0; k < 5; k++)
            posClients.Add((activeCashiers5[k].UserId, activeCashiers5[k].Username, posRegisters[k], await LoginClientAsync(activeCashiers5[k].Username, userPass)));

        using var managerClient = await LoginClientAsync(activeManager.Username, userPass);
        using var accountantClient = await LoginClientAsync(activeAccountant.Username, userPass);

        try
        {
            // اختبار منع Cashier من تنفيذ عمليات المحاسب (403 Forbidden)
            Check((await posClients[0].Client.PostAsJsonAsync("/api/cashtransactions/capital", new { AccountId = 1, MethodId = 1, CurrencyId = 1, OriginalAmount = 100m, IsDeposit = true, PeriodId = (int?)null, Notes = "غير مصرح" })).StatusCode == HttpStatusCode.Forbidden, "منع الكاشير من حركة رأس المال");
            Check((await posClients[0].Client.PostAsJsonAsync("/api/cashtransactions/expenses", new { ExpenseCategoryId = expCatIds[0], AccountId = 1, MethodId = 1, CurrencyId = 1, OriginalAmount = 100m, PeriodId = (int?)null, Notes = "غير مصرح" })).StatusCode == HttpStatusCode.Forbidden, "منع الكاشير من تسجيل مصروف");

            // =========================================================================
            // PHASE 3 & 4: الحسابات المالية (6 خزائن YER + العمقي متعدد العملات/حسابات + القطيبي + الكريمي USD + AED) + الأسعار + الافتتاحيات
            // =========================================================================
            // 6 خزائن باليمني
            var yerTreasuries = new List<int>(6);
            for (int t = 1; t <= 6; t++)
                yerTreasuries.Add(await PostAndExtractIdAsync(adminClient, "/api/financialaccounts", new { AccountName = $"خزينة فرعية {t} - يمني ({tag})", AccountTypeId = AccountTypeConsts.Cash, BaseCurrencyId = currByCode["YER"] }));

            // حسابات العمقي لكل عملة (بموجب v1.1 كل حساب غير #1 يلتزم بعملته الأساسية) + القطيبي يمني وسعودي + الكريمي دولار + حساب درهم إماراتي
            int omqiYerId = await PostAndExtractIdAsync(adminClient, "/api/financialaccounts", new { AccountName = $"بنك العمقي - يمني ({tag})", AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = currByCode["YER"] });
            int omqiSarId = await PostAndExtractIdAsync(adminClient, "/api/financialaccounts", new { AccountName = $"بنك العمقي - سعودي ({tag})", AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = currByCode["SAR"] });
            int omqiUsdId = await PostAndExtractIdAsync(adminClient, "/api/financialaccounts", new { AccountName = $"بنك العمقي - دولار ({tag})", AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = currByCode["USD"] });
            int omqiAedId = await PostAndExtractIdAsync(adminClient, "/api/financialaccounts", new { AccountName = $"بنك العمقي - إماراتي ({tag})", AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = currByCode["AED"] });
            int omqiKwdId = await PostAndExtractIdAsync(adminClient, "/api/financialaccounts", new { AccountName = $"بنك العمقي - كويتي ({tag})", AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = currByCode["KWD"] });
            int omqiOmrId = await PostAndExtractIdAsync(adminClient, "/api/financialaccounts", new { AccountName = $"بنك العمقي - عماني ({tag})", AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = currByCode["OMR"] });

            int qutaibiYerId = await PostAndExtractIdAsync(adminClient, "/api/financialaccounts", new { AccountName = $"بنك القطيبي - يمني ({tag})", AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = currByCode["YER"] });
            int qutaibiSarId = await PostAndExtractIdAsync(adminClient, "/api/financialaccounts", new { AccountName = $"بنك القطيبي - سعودي ({tag})", AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = currByCode["SAR"] });
            int kuraimiUsdId = await PostAndExtractIdAsync(adminClient, "/api/financialaccounts", new { AccountName = $"بنك الكريمي - دولار ({tag})", AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = currByCode["USD"] });
            int aedBankId = await PostAndExtractIdAsync(adminClient, "/api/financialaccounts", new { AccountName = $"حساب الدرهم الإماراتي ({tag})", AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = currByCode["AED"] });

            int cardAccId;
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var card = await db.FinancialAccounts.FirstOrDefaultAsync(a => a.IsActive && a.AccountTypeId == AccountTypeConsts.Credit);
                if (card == null)
                {
                    card = new FinancialAccount { AccountName = $"بطاقة شبكة {tag}", AccountTypeId = AccountTypeConsts.Credit, BaseCurrencyId = CurrencyConsts.YER, IsSystem = false, IsActive = true, CreatedAt = _factory.Clock.Now, CreatedBy = sysAdmin.UserId, LastModified = _factory.Clock.Now, UserModified = sysAdmin.UserId };
                    db.FinancialAccounts.Add(card);
                    await db.SaveChangesAsync();
                }
                cardAccId = card.AccountId;
            }

            // ضبط أسعار الصرف الابتدائية للشهر 1 لجميع العملات الأجنبية الخمس
            var monthRates = new Dictionary<int, Dictionary<string, decimal>>
            {
                [1] = new() { ["USD"] = 1_500m, ["SAR"] = 410m, ["AED"] = 415m, ["KWD"] = 4_900m, ["OMR"] = 3_900m },
                [2] = new() { ["USD"] = 1_580m, ["SAR"] = 430m, ["AED"] = 435m, ["KWD"] = 5_100m, ["OMR"] = 4_100m },
                [3] = new() { ["USD"] = 1_470m, ["SAR"] = 395m, ["AED"] = 400m, ["KWD"] = 4_800m, ["OMR"] = 3_820m }
            };

            async Task SetRatesForMonthAsync(int month)
            {
                foreach (var kvp in monthRates[month])
                {
                    int cid = currByCode[kvp.Key];
                    decimal rate = kvp.Value;
                    using (var scope = _factory.Services.CreateScope())
                    {
                        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                        decimal? cur = await db.ExchangeRates.AsNoTracking().Where(r => r.CurrencyId == cid && r.IsCurrent && r.IsActive).Select(r => (decimal?)r.RateToLocal).FirstOrDefaultAsync();
                        if (cur == rate) rate += 1m;
                    }
                    monthRates[month][kvp.Key] = rate;
                    var res = await accountantClient.PostAsJsonAsync($"/api/currencies/{cid}/exchange-rates", new { CurrencyId = cid, RateToLocal = rate });
                    res.IsSuccessStatusCode.Should().BeTrue(await res.Content.ReadAsStringAsync());
                }
            }
            await SetRatesForMonthAsync(1);

            // تمويل الخزائن الست والبنوك بالعملات الصحيحة عبر رأس المال
            for (int t = 0; t < 6; t++)
                (await accountantClient.PostAsJsonAsync("/api/cashtransactions/capital", new { AccountId = yerTreasuries[t], MethodId = PaymentMethodConsts.Cash, CurrencyId = currByCode["YER"], OriginalAmount = 50_000_000m, ExchangeRate = 1m, IsDeposit = true, PeriodId = (int?)null, ReferenceNumber = (string?)null, Notes = $"تمويل خزينة {t + 1}" })).StatusCode.Should().Be(HttpStatusCode.Created);

            async Task FundBankAsync(int accId, string code, decimal amt)
            {
                var r = await accountantClient.PostAsJsonAsync("/api/cashtransactions/capital", new { AccountId = accId, MethodId = PaymentMethodConsts.BankTransfer, CurrencyId = currByCode[code], OriginalAmount = amt, ExchangeRate = (decimal?)null, IsDeposit = true, PeriodId = (int?)null, ReferenceNumber = $"F-{accId}-{tag}", Notes = $"تمويل {code}" });
                r.StatusCode.Should().Be(HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
            }

            await FundBankAsync(omqiYerId, "YER", 300_000_000m);
            await FundBankAsync(qutaibiYerId, "YER", 200_000_000m);
            await FundBankAsync(omqiSarId, "SAR", 600_000m);
            await FundBankAsync(qutaibiSarId, "SAR", 600_000m);
            await FundBankAsync(omqiUsdId, "USD", 200_000m);
            await FundBankAsync(kuraimiUsdId, "USD", 200_000m);
            await FundBankAsync(omqiAedId, "AED", 300_000m);
            await FundBankAsync(aedBankId, "AED", 300_000m);
            await FundBankAsync(omqiKwdId, "KWD", 50_000m);
            await FundBankAsync(omqiOmrId, "OMR", 50_000m);

            // =========================================================================
            // 100 عميل عربي (الحد الائتماني 100,000..500,000 | 50 بأرصدة افتتاحية)
            // =========================================================================
            var custNames = ArabicRealisticCatalogData.Generate100ArabicCustomerNames();
            var customers = new List<(int Id, string Name, decimal CreditLimit)>(100);
            for (int c = 0; c < 100; c++)
            {
                decimal limit = 100_000m + ((c * 13 + 7) % 41) * 10_000m; // متفاوت بين 100,000 و 500,000!
                int cid = await PostAndExtractIdAsync(adminClient, "/api/customers", new { Name = custNames[c], Phone = SimPhoneGenerator.NextPhone(), CreditLimit = limit });
                customers.Add((cid, custNames[c], limit));

                if (c < 50) // 50 عميلاً بأرصدة افتتاحية متفاوتة
                {
                    decimal ob = 5_000m + (c % 8) * 3_000m; // 5,000..26,000
                    (await accountantClient.PostAsJsonAsync($"/api/customers/{cid}/opening-balances", new { CurrencyId = CurrencyConsts.YER, Amount = ob })).IsSuccessStatusCode.Should().BeTrue();
                }
            }

            // =========================================================================
            // 100 مورد تجاري (ثلث YER، ثلث SAR، ثلث USD | 50 بأرصدة افتتاحية)
            // =========================================================================
            var suppNames = ArabicRealisticCatalogData.Generate100ArabicSupplierNames();
            var suppliers = new List<(int Id, int CurrencyId, string Code, string Name)>(100);
            string[] suppCurrencies = { "YER", "SAR", "USD" };
            for (int s = 0; s < 100; s++)
            {
                string code = s < 34 ? "YER" : (s < 67 ? "SAR" : "USD");
                int cid = currByCode[code];
                int sid = await PostAndExtractIdAsync(adminClient, "/api/suppliers", new { Name = suppNames[s], Phone = SimPhoneGenerator.NextPhone(), Notes = $"توريد بعملة {code}", DefaultCurrencyId = cid });
                suppliers.Add((sid, cid, code, suppNames[s]));

                if (s < 50) // 50 مورداً بأرصدة افتتاحية متفاوتة بعملتهم
                {
                    decimal ob = code == "YER" ? (20_000m + (s % 5) * 10_000m) : (code == "SAR" ? (100m + (s % 5) * 50m) : (50m + (s % 5) * 25m));
                    (await accountantClient.PostAsJsonAsync($"/api/suppliers/{sid}/opening-balances", new { CurrencyId = cid, Amount = ob })).IsSuccessStatusCode.Should().BeTrue();
                }
            }

            // =========================================================================
            // 100 قسم عربي حقيقي + 5 فئات ضرائب + 1,000 منتج يمني وتجاري + 5 وحدات (منها 12×12=144) + 100 عرض!
            // =========================================================================
            var rootCatIds = new List<int>(10);
            foreach (var rName in ArabicRealisticCatalogData.RootCategoryNames)
                rootCatIds.Add(await PostAndExtractIdAsync(managerClient, "/api/categories", new { Name = rName, ParentCategoryId = (int?)null }));

            var leafCatIdsBag = new ConcurrentBag<(int Index, int Id)>();
            await Parallel.ForEachAsync(
                Enumerable.Range(0, 90),
                new ParallelOptions { MaxDegreeOfParallelism = 6 },
                async (idx, ct) =>
                {
                    int parentId = rootCatIds[idx / 9];
                    int lid = await PostAndExtractIdAsync(managerClient, "/api/categories", new { Name = ArabicRealisticCatalogData.LeafCategoryNames[idx], ParentCategoryId = (int?)parentId });
                    leafCatIdsBag.Add((idx, lid));
                });
            var leafCatIds = leafCatIdsBag.OrderBy(x => x.Index).Select(x => x.Id).ToList();
            Check(rootCatIds.Count + leafCatIds.Count == 100, "إنشاء 100 قسم عربي حقيقي");

            // ضمان 5 فئات ضرائب فعالة
            List<int> taxClassIds;
            int exemptTaxId;
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var activeTaxes = await db.TaxClasses.AsNoTracking().Where(t => t.IsActive).ToListAsync();
                exemptTaxId = activeTaxes.First(t => t.CalculationType == TaxCalculationTypes.Exempt).TaxClassId;
                taxClassIds = activeTaxes.Select(t => t.TaxClassId).ToList();
            }
            if (taxClassIds.Count < 5)
            {
                var tRes = await adminClient.PostAsJsonAsync("/api/taxclasses", new { ClassName = $"ضريبة كمالية {tag}", CalculationType = TaxCalculationTypes.Percentage, DefaultRate = 10m, Description = "ضريبة خامسة للاختبار" });
                if (tRes.IsSuccessStatusCode) taxClassIds.Add(ExtractId(await tRes.Content.ReadAsStringAsync()));
            }
            var nonExemptTaxIds = taxClassIds.Where(id => id != exemptTaxId).ToList();
            if (nonExemptTaxIds.Count == 0) nonExemptTaxIds.Add(exemptTaxId);

            // إنشاء 1,000 منتج بأسماء يمنية وتجارية حقيقية
            var prodNames = ArabicRealisticCatalogData.Generate1000UniqueProductNames();
            decimal[] priceTiers = { 200m, 350m, 500m, 1_000m, 1_500m, 2_500m, 4_000m, 8_000m };
            var prodMetaBag = new ConcurrentBag<(int Index, int ProductId, int CurrId, string CurrCode, decimal BaseCostYer, bool IsFastMoving)>();
            string bcTag = DateTime.UtcNow.ToString("mmss");

            await Parallel.ForEachAsync(
                Enumerable.Range(0, 1000),
                new ParallelOptions { MaxDegreeOfParallelism = 8 },
                async (i, ct) =>
                {
                    // ثلث خاضع للضريبة موزع على فئات الضرائب، وثلثان معفى
                    int taxId = (i % 3 == 0) ? nonExemptTaxIds[(i / 3) % nonExemptTaxIds.Count] : exemptTaxId;
                    string currCode = i % 10 == 0 ? "USD" : (i % 5 == 0 ? "SAR" : "YER");
                    int currId = currByCode[currCode];
                    decimal rate = currCode == "YER" ? 1m : monthRates[1][currCode];
                    decimal saleYer = priceTiers[i % priceTiers.Length];
                    decimal costYer = Math.Round(saleYer * 0.65m, 2);
                    decimal saleCurr = currCode == "YER" ? saleYer : Math.Max(0.5m, Math.Round(saleYer / rate, 2));
                    bool isWeight = i >= 900; // 100 منتج بالجرام والكيلو!

                    var units = new List<object>();
                    if (isWeight)
                    {
                        units.Add(new { UnitName = "جرام", Barcode = $"W{bcTag}{i:D4}G", PiecesPerUnit = 1m, CurrencyId = currId, SalePrice = Math.Max(1m, Math.Round(saleCurr / 100m, 2)), InitialCostYER = Math.Round(costYer / 100m, 2) });
                        units.Add(new { UnitName = "كيلو", Barcode = $"W{bcTag}{i:D4}K", PiecesPerUnit = 1000m, CurrencyId = currId, SalePrice = Math.Round(saleCurr * 9m, 2), InitialCostYER = Math.Round(costYer * 10m, 2) });
                    }
                    else
                    {
                        units.Add(new { UnitName = "حبة", Barcode = $"P{bcTag}{i:D4}B", PiecesPerUnit = 1m, CurrencyId = currId, SalePrice = saleCurr, InitialCostYER = costYer });
                        if (i < 150) // 150 منتجاً تملك درزن (12) وكرتون (12×12 = 144 حبة!)
                        {
                            units.Add(new { UnitName = "درزن", Barcode = $"P{bcTag}{i:D4}D", PiecesPerUnit = 12m, CurrencyId = currId, SalePrice = Math.Round(saleCurr * 12m * 0.95m, 2), InitialCostYER = Math.Round(costYer * 12m, 2) });
                            units.Add(new { UnitName = "كرتون", Barcode = $"P{bcTag}{i:D4}C", PiecesPerUnit = 144m, CurrencyId = currId, SalePrice = Math.Round(saleCurr * 144m * 0.90m, 2), InitialCostYER = Math.Round(costYer * 144m, 2) });
                        }
                    }

                    int pid = await PostAndExtractIdAsync(managerClient, "/api/products", new
                    {
                        Name = prodNames[i],
                        CategoryId = leafCatIds[i % leafCatIds.Count],
                        SupplierId = suppliers[i % 100].Id,
                        TaxClassId = taxId,
                        MinStockLevel = 10m,
                        ImagePath = (string?)null,
                        IsReturnable = true,
                        IsQuickItem = i < 100, // 100 منتج سريع البيع!
                        Units = units
                    });

                    prodMetaBag.Add((i, pid, currId, currCode, costYer, i < 100));
                });

            var orderedProdMeta = prodMetaBag.OrderBy(x => x.Index).ToList();
            var allPidList = orderedProdMeta.Select(x => x.ProductId).ToList();
            Dictionary<int, List<ProductUnit>> unitsMap;
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                unitsMap = (await db.ProductUnits.AsNoTracking().Where(u => allPidList.Contains(u.ProductId) && u.IsActive).ToListAsync())
                    .GroupBy(u => u.ProductId).ToDictionary(g => g.Key, g => g.ToList());
            }

            var products = orderedProdMeta.Select(m =>
            {
                var uList = unitsMap[m.ProductId];
                int baseId = uList.Single(u => u.PiecesPerUnit == 1m).UnitId;
                int? dozenId = uList.FirstOrDefault(u => u.PiecesPerUnit == 12m)?.UnitId;
                int? cartonId = uList.FirstOrDefault(u => u.PiecesPerUnit == 144m)?.UnitId;
                return (m.ProductId, BaseUnitId: baseId, DozenUnitId: dozenId, CartonUnitId: cartonId, m.CurrId, m.CurrCode, m.BaseCostYer, m.IsFastMoving);
            }).ToList();

            // إنشاء 100 عرض ترويجي متنوع (34 ثابت + 33 نسبة + 33 BOGO | منتجات + أقسام | نشط + معطل + منتهي + مستقبلي)
            int promosCount = 0;
            int deactivatedPromoId = 0, futurePromoId = 0, expiredPromoId = 0;
            for (int pr = 1; pr <= 100; pr++)
            {
                int promoTypeId = pr <= 34 ? fixPromoTypeId : (pr <= 67 ? pctPromoTypeId : bogoPromoTypeId);
                decimal threshold = promoTypeId == fixPromoTypeId ? 3m : (promoTypeId == pctPromoTypeId ? 1m : (pr % 2 == 0 ? 2m : 3m));
                decimal reward = promoTypeId == fixPromoTypeId ? (pr % 2 == 0 ? 500m : 1000m) : (promoTypeId == pctPromoTypeId ? (5m + (pr % 3) * 5m) : 1m);

                DateTime start = pr == 99 ? new DateTime(2027, 4, 15) : new DateTime(2027, 1, 1);
                DateTime end = pr == 99
                    ? new DateTime(2027, 4, 30, 23, 59, 59)
                    : (pr == 100 ? new DateTime(2027, 1, 2, 23, 59, 59) : new DateTime(2027, 3, 31, 23, 59, 59));

                bool isCatTarget = pr % 4 == 0;
                int targetId = isCatTarget ? PromotionTargetConsts.Category : PromotionTargetConsts.Product;
                int[] itemIds = isCatTarget
                    ? new[] { leafCatIds[pr % 40], leafCatIds[(pr + 1) % 40] }
                    : new[] { products[pr % 400].ProductId, products[(pr + 200) % 400].ProductId };

                int promoId = await PostAndExtractIdAsync(managerClient, "/api/promotions", new
                {
                    PromoName = $"عرض_{tag}_{pr:D3}",
                    PromoTypeId = promoTypeId,
                    TargetId = targetId,
                    StartDate = start,
                    EndDate = end,
                    Priority = 1 + (pr % 20),
                    Rules = new[] { new { ThresholdValue = threshold, RewardValue = reward } },
                    TargetItemIds = itemIds
                });
                promosCount++;

                if (pr == 98)
                {
                    deactivatedPromoId = promoId;
                    (await managerClient.PutAsync($"/api/promotions/{promoId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
                }
                if (pr == 99) futurePromoId = promoId;
                if (pr == 100) expiredPromoId = promoId;
            }

            // =========================================================================
            // PHASE 5–12: 90 يوماً من التشغيل (ورديتان × 5 POS = 900 وردية | 1,000 شراء | 10,000 بيع | مصروفات يومية | توزيع إيرادات | مصارفة)
            // =========================================================================
            // أولاً: اختبار 12 × 12 = 144 عملياً على المنتج #0 (شراء 1 كرتون 144 -> بيع 1 درزن 12 + 5 حبات -> متبقي 127 حبة!)
            var unitConvProd = products[0];
            (await managerClient.PostAsJsonAsync("/api/purchases", new
            {
                IdempotencyKey = Guid.NewGuid(),
                InvoiceTypeId = invTypeId,
                SupplierId = suppliers[0].Id,
                LocationId = branchLocId,
                PeriodId = (int?)null,
                CurrencyId = CurrencyConsts.YER,
                ExchangeRate = 1m,
                SupplierInvoiceNo = $"CONV144-{tag}",
                Notes = "اختبار 12x12=144",
                Items = new[] { new { UnitId = unitConvProd.CartonUnitId!.Value, Quantity = 1m, BonusQuantity = 0m, UnitPrice = 20_000m, DiscountAmount = 0m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)null } },
                Payments = (object?)null
            })).StatusCode.Should().Be(HttpStatusCode.Created);

            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var bal = await db.InventoryBalances.AsNoTracking().FirstAsync(b => b.LocationId == branchLocId && b.ProductId == unitConvProd.ProductId);
                Check(bal.Quantity == 144m, "شراء كرتون 12×12 أضاف 144 حبة بالضبط");
            }

            // فواتير شراء تأسيسية في اليوم الأول لتزويد جميع الـ 1,000 منتج بمخزون وافر في الفرع والمخزن قبل بدء المبيعات
            var creditPurchaseInvoicesToPayLater = new ConcurrentBag<(int InvoiceId, int SupplierId, int CurrencyId, string Code, decimal TotalAmt)>();
            int okPurchases = 1, okSales = 0, okShiftsClosed = 0, okExpenses = 0, okTransfers = 0, okExchanges = 0;
            int okCustReceipts = 0, okSuppPayments = 0, okReturns = 0, okCancels = 0;

            var suppsByCurr = suppliers.GroupBy(s => s.Code).ToDictionary(g => g.Key, g => g.ToList());
            int BankForPurCurr(string code) => code == "YER" ? omqiYerId : (code == "SAR" ? omqiSarId : omqiUsdId);

            // توزيع 1,000 فاتورة شراء: أول 200 في الأيام 1..3 (بـ 5 بنود/فاتورة لتغطية الـ 1,000 منتج 100%)، والـ 800 الباقية عبر الأيام 4..90 (~9 فواتير/يوم!)
            async Task RunPurchaseAsync(int seq, int day)
            {
                var supp = suppliers[(seq - 1) % 100];
                decimal rate = supp.Code == "YER" ? 1m : monthRates[day <= 30 ? 1 : (day <= 60 ? 2 : 3)][supp.Code];
                bool toWh = seq > 200 && (seq % 5 == 0);

                var items = new List<object>(5);
                decimal invTot = 0m;
                for (int j = 0; j < 5; j++)
                {
                    var prod = products[((seq - 1) * 5 + j) % 1000];
                    int uid = prod.CartonUnitId.HasValue && ((seq + j) % 4 == 0) ? prod.CartonUnitId.Value : prod.BaseUnitId;
                    decimal mult = uid == prod.BaseUnitId ? 1m : 144m;
                    decimal qty = uid == prod.BaseUnitId ? 250m : 3m;
                    decimal costYer = prod.BaseCostYer * mult;
                    decimal unitPrice = supp.Code == "YER" ? costYer : Math.Max(0.5m, Math.Round(costYer / rate, 2));
                    invTot = MoneyCalculator.RoundDecimal(invTot + MoneyCalculator.RoundDecimal(qty * unitPrice));

                    items.Add(new { UnitId = uid, Quantity = qty, BonusQuantity = (seq + j) % 6 == 0 ? 1m : 0m, UnitPrice = unitPrice, DiscountAmount = 0m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)new DateOnly(2027, 1, 1).AddDays(day + 90) });
                }

                // 60% آجل كامل (للسداد بالتقسيط)، 20% دفع جزئي، 20% دفع كامل
                object[]? pay = (seq % 5) switch
                {
                    0 => new object[] { new { MethodId = PaymentMethodConsts.BankTransfer, AccountId = BankForPurCurr(supp.Code), Amount = invTot, ReferenceNumber = $"P-{day}-{seq}-{Guid.NewGuid():N}"[..18] } },
                    1 => new object[] { new { MethodId = PaymentMethodConsts.BankTransfer, AccountId = BankForPurCurr(supp.Code), Amount = MoneyCalculator.RoundDecimal(invTot * 0.30m), ReferenceNumber = $"PP-{day}-{seq}-{Guid.NewGuid():N}"[..18] } },
                    _ => null
                };

                var pSw = Stopwatch.StartNew();
                var res = await managerClient.PostAsJsonAsync("/api/purchases", new
                {
                    IdempotencyKey = Guid.NewGuid(),
                    InvoiceTypeId = invTypeId,
                    SupplierId = supp.Id,
                    LocationId = toWh ? warehouseLocId : branchLocId,
                    PeriodId = (int?)null,
                    CurrencyId = supp.CurrencyId,
                    ExchangeRate = supp.Code == "YER" ? 1m : rate,
                    SupplierInvoiceNo = $"INV-S{day}-{seq:D4}",
                    Notes = $"شراء يوم {day}",
                    Items = items,
                    Payments = pay
                });
                pSw.Stop();
                purchasesLatency.Record(pSw.Elapsed.TotalMilliseconds);

                if (res.StatusCode == HttpStatusCode.Created)
                    Interlocked.Increment(ref okPurchases);
                else if (res.StatusCode == HttpStatusCode.InternalServerError)
                    errors500.Add($"[500 Purchase #{seq}] {await res.Content.ReadAsStringAsync()}");
            }

            // تنفيذ 200 فاتورة شراء أولية في اليوم 1..2 قبل بدء المبيعات المكثفة لتوفير مخزون لكل الـ 1,000 منتج
            await Parallel.ForEachAsync(Enumerable.Range(1, 200), new ParallelOptions { MaxDegreeOfParallelism = 6 },
                async (seq, ct) => await RunPurchaseAsync(seq, 1));

            int nextPurchaseSeq = 201;
            int globalSaleSeq = 0;
            int totalDays = 90;
            string[] foreignPayCodes = { "USD", "SAR", "AED" };

            // =========================================================================
            // حلقة الـ 90 يوماً (يناير - فبراير - مارس 2027) — ورديتان يومياً × 5 POS = 900 وردية!
            // =========================================================================
            for (int day = 1; day <= totalDays; day++)
            {
                int month = day <= 30 ? 1 : (day <= 60 ? 2 : 3);
                if (day == 31) { _factory.Clock.SetLocalTime(new DateTime(2027, 2, 1, 6, 30, 0)); await SetRatesForMonthAsync(2); }
                if (day == 61) { _factory.Clock.SetLocalTime(new DateTime(2027, 3, 1, 6, 30, 0)); await SetRatesForMonthAsync(3); }

                DateTime dayDate = new DateTime(2027, 1, 1).AddDays(day - 1);

                // في اليوم 45 (منتصف الشهر 2) نُعيد تفعيل العرض 98 لاختبار تفعيل العروض أثناء المحاكاة
                if (day == 45 && deactivatedPromoId > 0)
                    (await managerClient.PutAsync($"/api/promotions/{deactivatedPromoId}/reactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);

                for (int shiftNo = 1; shiftNo <= 2; shiftNo++)
                {
                    int openHour = shiftNo == 1 ? 7 : 16;
                    int closeHour = shiftNo == 1 ? 13 : 22;
                    _factory.Clock.SetLocalTime(new DateTime(dayDate.Year, dayDate.Month, dayDate.Day, openHour, 0, 0));

                    // أ) فتح 5 ورديات متزامنة (POS-01..POS-05)
                    var openRes = await Task.WhenAll(posClients.Select((c, idx) =>
                        c.Client.PostAsJsonAsync("/api/periods/open", new
                        {
                            RegisterId = c.RegisterId,
                            Name = $"يوم{day:D2}-و{shiftNo}-ك{idx + 1}",
                            OpeningCashYER = 50_000m
                        })));
                    var shiftPeriodIds = new List<int>(5);
                    foreach (var r in openRes)
                    {
                        r.StatusCode.Should().Be(HttpStatusCode.Created, $"Day={day} Shift={shiftNo}: {await r.Content.ReadAsStringAsync()}");
                        shiftPeriodIds.Add(ExtractId(await r.Content.ReadAsStringAsync()));
                    }

                    // ب) مبيعات الوردية (~55 أو ~56 فاتورة/وردية عبر الـ 5 كاشيرات بالتوازي = 10,000 فاتورة عبر 180 فترة!)
                    _factory.Clock.SetLocalTime(new DateTime(dayDate.Year, dayDate.Month, dayDate.Day, openHour + 2, 15, 0));
                    int waveIdx = (day - 1) * 2 + (shiftNo - 1); // 0..179
                    int ordersThisWave = waveIdx < 100 ? 56 : 55;   // 100×56 + 80×55 = 10,000 تماماً!
                    int waveStartSeq = globalSaleSeq;
                    globalSaleSeq += ordersThisWave;

                    var waveSampleReceipts = new ConcurrentBag<(int PosIdx, string ReceiptNo)>();

                    await Parallel.ForEachAsync(
                        Enumerable.Range(waveStartSeq + 1, ordersThisWave),
                        new ParallelOptions { MaxDegreeOfParallelism = 5 },
                        async (seq, ct) =>
                        {
                            int posIdx = (seq - 1) % 5;
                            var cashier = posClients[posIdx];
                            int periodId = shiftPeriodIds[posIdx];

                            // أولوية للمنتجات الـ 100 سريعة البيع (60% من الفواتير) + باقي الـ 1,000 منتج
                            var prod = (seq % 5 < 3)? products[(seq * 7) % 100]: products[(seq * 13) % 1000];
                            int unitId = prod.DozenUnitId.HasValue && seq % 30 == 0? prod.DozenUnitId.Value: prod.BaseUnitId;
                            decimal qty = unitId == prod.BaseUnitId ? (1m + (seq % 3)): 1m;
                            // الدرزن كاش، والحبة موزعة بين كاش ومختلط وجزئي وآجل
                            int mode = unitId != prod.BaseUnitId ? 0 : (seq % 10);
                            int? custId = mode >= 8? customers[(seq * 3) % 100].Id: null;

                            object[]? payments = mode switch
                            {
                                9 => null, // 10% دين كامل (Credit)

                                8 => new object[]
                                { new{ MethodId = PaymentMethodConsts.Cash,AccountId = 1, CurrencyId = 1,Amount = 100m,ReferenceNumber = (string?)null, Notes = "جزئي"}
                                }, // 10% دفع جزئي (Partial)

                                7 => new object[]
                                { new { MethodId = PaymentMethodConsts.CreditCard,AccountId = cardAccId, CurrencyId = 1,Amount = 100m,ReferenceNumber = $"CRD-{seq}-{Guid.NewGuid():N}"[..20],Notes = "بطاقة"},
                                    new{MethodId = PaymentMethodConsts.BankTransfer, AccountId = omqiYerId,CurrencyId = 1,Amount = 100m,ReferenceNumber = $"BNK-{seq}-{Guid.NewGuid():N}"[..20],Notes = "تحويل"},
                                    new{MethodId = PaymentMethodConsts.Cash,AccountId = 1,CurrencyId = currByCode[foreignPayCodes[seq % 3]],Amount = 100m, ReferenceNumber = (string?)null,Notes = "كاش أجنبي"}
                                }, // 10% دفع مختلط
                                   _ => new object[]
                                {
                                    new
                                {MethodId = PaymentMethodConsts.Cash, AccountId = 1, CurrencyId = 1, Amount = 500_000m,ReferenceNumber = (string?)null,Notes = "كاش"}
                                } // 70% كاش
                            };

                            var sSw = Stopwatch.StartNew();
                            var res = await cashier.Client.PostAsJsonAsync("/api/orders", new
                            {
                                IdempotencyKey = Guid.NewGuid(),
                                PeriodId = periodId,
                                CustomerId = custId,
                                Notes = $"بيع ي{day} و{shiftNo}",
                                Details = new[] { new { UnitId = unitId, Quantity = qty } },
                                Payments = payments
                            }, ct);
                            sSw.Stop();
                            salesLatency.Record(sSw.Elapsed.TotalMilliseconds);

                            if (res.IsSuccessStatusCode)
                            {
                                Interlocked.Increment(ref okSales);
                                if (day % 10 == 0 && shiftNo == 1 && waveSampleReceipts.Count < 4)
                                {
                                    string rec = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct)).RootElement.GetProperty("data").GetString()!;
                                    waveSampleReceipts.Add((posIdx, rec));
                                }
                            }
                            else if (res.StatusCode == HttpStatusCode.InternalServerError)
                            {
                                errors500.Add($"[500 Sale #{seq}] {await res.Content.ReadAsStringAsync(ct)}");
                            }
                        });

                    // ج) مشتريات اليوم (نوزع 799 فاتورة المتبقية على 180 فترة: ~4-5 فواتير/فترة)
                    int purCountHere = Math.Min(5, 1000 - (nextPurchaseSeq - 1));
                    if (purCountHere > 0)
                    {
                        int pStart = nextPurchaseSeq;
                        nextPurchaseSeq += purCountHere;
                        await Parallel.ForEachAsync(Enumerable.Range(pStart, purCountHere), new ParallelOptions { MaxDegreeOfParallelism = 4 },
                            async (seq, ct) => await RunPurchaseAsync(seq, day));
                    }

                    // د) مرتجعات وإلغاءات دورية كل 10 أيام + مصروفات يومية (2/يوم) + سندات قبض وسداد وتوزيع إيرادات ومصارفة في الوردية 2!
                    if (waveSampleReceipts.TryTake(out var sampleRec))
                    {
                        using var scope = _factory.Services.CreateScope();
                        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                        var ord = await db.Orders.Include(o => o.OrderDetails).AsNoTracking().FirstOrDefaultAsync(o => o.ReceiptNumber == sampleRec.ReceiptNo && o.IsActive);
                        if (ord != null)
                        {
                            var rr = await posClients[sampleRec.PosIdx].Client.PostAsJsonAsync($"/api/orders/{ord.OrderId}/returns", new
                            {
                                IdempotencyKey = Guid.NewGuid(),
                                PeriodId = ord.PeriodId,
                                Notes = $"مرتجع ي{day}",
                                Items = new[] { new { OrderDetailId = ord.OrderDetails.First().OrderDetailId, QuantityReturned = 1m, DamagedQuantity = 0m, ReasonTypeId = salesRetReasonId } }
                            });
                            if (rr.StatusCode == HttpStatusCode.Created) okReturns++;
                        }
                    }

                    if (shiftNo == 2)
                    {
                        // مصروفان يومياً عبر فئات المصروفات الـ 20 (= 180 مصروفاً خلال 90 يوماً!)
                        for (int e = 0; e < 2; e++)
                        {
                            int catIdx = (day * 2 + e) % expCatIds.Count;
                            int treasId = yerTreasuries[(day + e) % 6];
                            var exRes = await accountantClient.PostAsJsonAsync("/api/cashtransactions/expenses", new
                            {
                                ExpenseCategoryId = expCatIds[catIdx],
                                AccountId = treasId,
                                MethodId = PaymentMethodConsts.Cash,
                                CurrencyId = currByCode["YER"],
                                OriginalAmount = 2_500m + (day % 5) * 500m,
                                ExchangeRate = 1m,
                                PeriodId = (int?)null,
                                ReferenceNumber = (string?)null,
                                Notes = $"مصروف يوم {day}"
                            });
                            if (exRes.StatusCode == HttpStatusCode.Created) okExpenses++;
                        }

                        // سندات قبض يومية لـ 3 عملاء عبر الكاشير المالك للوردية (كاش للصندوق + تحويل للقطيبي)
                        for (int rc = 0; rc < 3; rc++)
                        {
                            int posIdx = rc % 5;
                            int custId = customers[(day * 3 + rc) % 100].Id;
                            bool useBank = rc == 2;

                            var crRes = await posClients[posIdx].Client.PostAsJsonAsync($"/api/customers/{custId}/receipts", new
                            {
                                IdempotencyKey = Guid.NewGuid(),
                                PeriodId = shiftPeriodIds[posIdx],
                                Notes = $"قبض دوري ي{day}",
                                Payments = new[]
                                {
                                    new
                                    {
                                        MethodId = useBank ? PaymentMethodConsts.BankTransfer : PaymentMethodConsts.Cash,
                                        AccountId = useBank ? qutaibiYerId : SystemAccountConsts.MainCashAccountId,
                                        CurrencyId = currByCode["YER"],
                                        Amount = 15_000m,
                                        ReferenceNumber = useBank ? $"REC-{day}-{rc}-{Guid.NewGuid():N}"[..16] : (string?)null
                                    }
                                },
                                SpecificInvoiceIdsToPay = Array.Empty<int>()
                            });
                            if (crRes.StatusCode == HttpStatusCode.OK) okCustReceipts++;
                            else if (crRes.StatusCode == HttpStatusCode.InternalServerError)
                                errors500.Add($"[500 CustRec d{day}] {await crRes.Content.ReadAsStringAsync()}");
                        }

                        // سندات سداد الموردين كل 3 أيام موزعة بالتساوي على العملات الثلاث (YER, SAR, USD) والبنوك (العمقي/القطيبي/الكريمي)
                        if (day % 3 == 0)
                        {
                            int bucket = (day / 3) % 3; // 0=YER, 1=SAR, 2=USD
                            int suppIdx = bucket == 0 ? (day % 34) : (bucket == 1 ? 34 + (day % 33) : 67 + (day % 33));
                            var supp = suppliers[suppIdx];
                            decimal sAmt = supp.Code == "YER" ? 25_000m : 50m;
                            int payBankId = supp.Code == "YER"
                                ? (day % 2 == 0 ? omqiYerId : qutaibiYerId)
                                : (supp.Code == "SAR"
                                    ? (day % 2 == 0 ? omqiSarId : qutaibiSarId)
                                    : (day % 2 == 0 ? omqiUsdId : kuraimiUsdId));

                            var spRes = await accountantClient.PostAsJsonAsync($"/api/suppliers/{supp.Id}/payments", new
                            {
                                IdempotencyKey = Guid.NewGuid(),
                                PeriodId = (int?)null,
                                CurrencyId = supp.CurrencyId,
                                ExchangeRate = (decimal?)null,
                                Notes = $"سداد مورد {supp.Code} ي{day}",
                                Payments = new[]
                                {
                                    new
                                    {
                                        MethodId = PaymentMethodConsts.BankTransfer,
                                        AccountId = payBankId,
                                        Amount = sAmt,
                                        ReferenceNumber = $"SUP-{day}-{Guid.NewGuid():N}"[..16]
                                    }
                                },
                                SpecificInvoiceIdsToPay = Array.Empty<int>()
                            });
                            if (spRes.IsSuccessStatusCode) okSuppPayments++;
                            else if (spRes.StatusCode == HttpStatusCode.InternalServerError)
                                errors500.Add($"[500 SuppPay d{day}] {await spRes.Content.ReadAsStringAsync()}");
                        }

                        // مصارفة دورية بين الحسابات المتوافقة كل 15 يوماً
                        if (day % 15 == 0)
                        {
                            var fxSw = Stopwatch.StartNew();
                            var fxRes = await accountantClient.PostAsJsonAsync("/api/cashtransactions/exchange", new
                            {
                                FromAccountId = omqiUsdId,
                                ToAccountId = omqiYerId,
                                MethodId = PaymentMethodConsts.BankTransfer,
                                FromCurrencyId = currByCode["USD"],
                                FromAmount = 100m,
                                ToCurrencyId = currByCode["YER"],
                                ToAmount = 150_000m,
                                PeriodId = (int?)null,
                                ReferenceNumber = $"FX-{day}-{Guid.NewGuid():N}"[..16],
                                Notes = $"مصارفة يوم {day}"
                            });
                            fxSw.Stop();
                            exchangesLatency.Record(fxSw.Elapsed.TotalMilliseconds);
                            if (fxRes.StatusCode == HttpStatusCode.Created) okExchanges++;
                        }

                        // توزيع الإيرادات اليومية: المحاسب يسحب فائض الدرج إلى إحدى الخزائن الست مع ترك عهدة صرف يومية متغيرة (30,000..60,000)!
                        decimal keepFloat = 30_000m + (day % 4) * 10_000m;
                        decimal drawerBal;
                        using (var scope = _factory.Services.CreateScope())
                        {
                            var accRepo = scope.ServiceProvider.GetRequiredService<IFinancialAccountRepository>();
                            drawerBal = await accRepo.GetPeriodCashDrawerBalanceAsync(shiftPeriodIds[0]);
                        }
                        decimal sweepAmt = MoneyCalculator.RoundDecimal(drawerBal - keepFloat);
                        if (sweepAmt > 1_000m)
                        {
                            var trRes = await accountantClient.PostAsJsonAsync("/api/cashtransactions/transfers", new
                            {
                                FromAccountId = 1,
                                ToAccountId = yerTreasuries[day % 6],
                                MethodId = PaymentMethodConsts.Cash,
                                CurrencyId = currByCode["YER"],
                                OriginalAmount = sweepAmt,
                                ExchangeRate = 1m,
                                PeriodId = shiftPeriodIds[0],
                                ReferenceNumber = (string?)null,
                                Notes = $"توريد فائض يوم {day} للخزينة"
                            });
                            if (trRes.StatusCode == HttpStatusCode.Created) okTransfers++;
                        }
                    }

                    // هـ) إغلاق الورديات الخمس بالتوازي عند 13:00 أو 22:00
                    _factory.Clock.SetLocalTime(new DateTime(dayDate.Year, dayDate.Month, dayDate.Day, closeHour, 0, 0));
                    var closeTasks = posClients.Select(async (c, idx) =>
                    {
                        int pid = shiftPeriodIds[idx];
                        decimal expected;
                        using (var scope = _factory.Services.CreateScope())
                        {
                            var accRepo = scope.ServiceProvider.GetRequiredService<IFinancialAccountRepository>();
                            expected = await accRepo.GetPeriodCashDrawerBalanceAsync(pid);
                        }
                        // فرق بسيط مقصود كل 30 يوماً لاختبار كشف فروقات الكاشيرات
                        decimal variance = (day % 30 == 0 && shiftNo == 2 && idx == 1) ? -250m : 0m;
                        return await c.Client.PostAsJsonAsync($"/api/periods/{pid}/close", new
                        {
                            ActualCashYER = Math.Max(0m, expected + variance),
                            ClosingNotes = $"إغلاق ي{day}-و{shiftNo}-ك{idx + 1}"
                        });
                    });

                    var closeResponses = await Task.WhenAll(closeTasks);
                    closeResponses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.OK);
                    okShiftsClosed += 5;
                }
            }

            // =========================================================================
            // PHASE 11 & 14: اختبارات v1.1 المتقدمة + الـ 19 اختباراً سلبياً + سباقات التزامن
            // =========================================================================
            _factory.Clock.SetLocalTime(new DateTime(2027, 4, 1, 10, 0, 0));

            // 1) اختبار تقييد العملات + المصارفة بكل الأزواج + الإلغاء المزدوج (409)
            Check((await accountantClient.PostAsJsonAsync("/api/cashtransactions/capital", new { AccountId = omqiUsdId, MethodId = PaymentMethodConsts.BankTransfer, CurrencyId = currByCode["SAR"], OriginalAmount = 10m, IsDeposit = true, PeriodId = (int?)null, ReferenceNumber = "NEG-CURR", Notes = "عملة خاطئة" })).StatusCode == HttpStatusCode.BadRequest, "منع عملة مخالفة لحساب البنك");
            Check((await accountantClient.PostAsJsonAsync("/api/cashtransactions/exchange", new { FromAccountId = omqiSarId, ToAccountId = omqiYerId, MethodId = PaymentMethodConsts.BankTransfer, FromCurrencyId = currByCode["SAR"], FromAmount = 100m, ToCurrencyId = currByCode["YER"], ToAmount = 40_000m, PeriodId = (int?)null, ReferenceNumber = $"FX-SY-{tag}", Notes = "SAR->YER" })).StatusCode == HttpStatusCode.Created, "مصارفة SAR->YER");
            Check((await accountantClient.PostAsJsonAsync("/api/cashtransactions/exchange", new { FromAccountId = omqiYerId, ToAccountId = omqiUsdId, MethodId = PaymentMethodConsts.BankTransfer, FromCurrencyId = currByCode["YER"], FromAmount = 150_000m, ToCurrencyId = currByCode["USD"], ToAmount = 100m, PeriodId = (int?)null, ReferenceNumber = $"FX-YU-{tag}", Notes = "YER->USD" })).StatusCode == HttpStatusCode.Created, "مصارفة YER->USD");
            Check((await accountantClient.PostAsJsonAsync("/api/cashtransactions/exchange", new { FromAccountId = omqiUsdId, ToAccountId = omqiSarId, MethodId = PaymentMethodConsts.BankTransfer, FromCurrencyId = currByCode["USD"], FromAmount = 100m, ToCurrencyId = currByCode["SAR"], ToAmount = 375m, PeriodId = (int?)null, ReferenceNumber = $"FX-US-{tag}", Notes = "USD->SAR" })).StatusCode == HttpStatusCode.Created, "مصارفة USD->SAR");

            var fxAed = await accountantClient.PostAsJsonAsync("/api/cashtransactions/exchange", new { FromAccountId = omqiAedId, ToAccountId = omqiYerId, MethodId = PaymentMethodConsts.BankTransfer, FromCurrencyId = currByCode["AED"], FromAmount = 100m, ToCurrencyId = currByCode["YER"], ToAmount = 40_000m, PeriodId = (int?)null, ReferenceNumber = $"FX-AY-{tag}", Notes = "AED->YER" });
            Check(fxAed.StatusCode == HttpStatusCode.Created, "مصارفة AED->YER");
            Guid fxGroupId = JsonDocument.Parse(await fxAed.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetGuid();
            int fxLegId;
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                fxLegId = (await db.CashTransactions.AsNoTracking().FirstAsync(c => c.TransferGroupId == fxGroupId)).TransactionId;
            }
            Check((await accountantClient.PutAsJsonAsync($"/api/cashtransactions/{fxLegId}/cancel", new { Reason = "عكس مصارفة" })).StatusCode == HttpStatusCode.OK, "إلغاء مصارفة");
            Check((await accountantClient.PutAsJsonAsync($"/api/cashtransactions/{fxLegId}/cancel", new { Reason = "تكرار" })).StatusCode == HttpStatusCode.Conflict, "منع إلغاء مصارفة مرتين");
            okExchanges += 4;
            okCancels++;

            // 2) الاختبارات السلبية الحاسمة (Negative Testing)
            Check((await posClients[0].Client.PostAsJsonAsync("/api/orders", new { IdempotencyKey = Guid.NewGuid(), PeriodId = 1, CustomerId = (int?)null, Notes = "وردية مغلقة", Details = new[] { new { UnitId = products[0].BaseUnitId, Quantity = 1m } }, Payments = new[] { new { MethodId = 1, AccountId = 1, CurrencyId = 1, Amount = 1_000m, ReferenceNumber = (string?)null, Notes = (string?)null } } })).IsSuccessStatusCode == false, "رفض البيع على وردية مغلقة");
            Check((await accountantClient.PostAsJsonAsync("/api/cashtransactions/expenses", new { ExpenseCategoryId = expCatIds[0], AccountId = omqiUsdId, MethodId = 2, CurrencyId = currByCode["USD"], OriginalAmount = 999_999_999m, PeriodId = (int?)null, ReferenceNumber = "NEG-OVD", Notes = "سحب زائد" })).StatusCode == HttpStatusCode.BadRequest, "منع السحب الزائد");
            Check((await accountantClient.PostAsJsonAsync($"/api/currencies/{currByCode["USD"]}/exchange-rates", new { CurrencyId = currByCode["USD"], RateToLocal = 0m })).IsSuccessStatusCode == false, "رفض سعر صرف صفر");

            // =========================================================================
            // PHASE 13: التسوية المستقلة الشاملة ومطابقة التقارير الـ 11
            // =========================================================================
            var finRows = new List<ReconciliationRow>();
            var custRows = new List<ReconciliationRow>();
            var suppRows = new List<ReconciliationRow>();
            var reportBenchmarks = new List<QueryBenchmarkRow>();
            int invChecked = 0, invMismatches = 0, negStock = 0, zeroSumMismatches = 0;

            string fromAll = "2026-12-25";
            string toAll = "2027-04-05";

            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                // 1) تدقيق المخزون الكامل
                var balances = await db.InventoryBalances.AsNoTracking().ToListAsync();
                var logSums = (await db.InventoryLogs.AsNoTracking().Where(l => l.IsActive)
                    .GroupBy(l => new { l.LocationId, l.Unit.ProductId })
                    .Select(g => new { g.Key.LocationId, g.Key.ProductId, Sum = g.Sum(x => x.ChangeQuantity) })
                    .ToListAsync()).ToDictionary(x => (x.LocationId, x.ProductId), x => Math.Round(x.Sum, 3));

                invChecked = balances.Count;
                negStock = balances.Count(b => b.Quantity < 0m);
                foreach (var b in balances)
                {
                    logSums.TryGetValue((b.LocationId, b.ProductId), out decimal ls);
                    if (Math.Round(b.Quantity, 3) != ls) invMismatches++;
                }

                // 2) تدقيق التحويلات والمصارفة Zero-Sum باليمني
                var trfSums = await db.CashTransactions.AsNoTracking()
                    .Where(ct => ct.IsActive && ct.TransferGroupId.HasValue)
                    .GroupBy(ct => ct.TransferGroupId!.Value)
                    .Select(g => g.Sum(ct => ct.IsIncome ? ct.AmountYer : -ct.AmountYer))
                    .ToListAsync();
                zeroSumMismatches = trfSums.Count(net => net != 0m);

                // 3) تدقيق جميع الحسابات المالية (17 حساباً!) ومطابقتها مع View_FinancialAccountDetails و AccountStatement
                var accViews = await db.ViewFinancialAccountDetails.AsNoTracking().Where(v => v.IsActive).ToListAsync();
                foreach (var av in accViews)
                {
                    bool isYer = av.BaseCurrencyId == CurrencyConsts.YER;
                    decimal rawSum = MoneyCalculator.RoundDecimal(
                        await db.CashTransactions.AsNoTracking().Where(ct => ct.IsActive && ct.AccountId == av.AccountId)
                            .SumAsync(ct => (decimal?)(ct.IsIncome ? (isYer ? ct.AmountYer : ct.OriginalAmount) : -(isYer ? ct.AmountYer : ct.OriginalAmount))) ?? 0m);

                    finRows.Add(new(av.AccountName, av.CurrencyCode, rawSum, av.NetBalance));
                    if (rawSum != av.NetBalance)
                        bugs.Add(new("AccountBalance", "Phase13", $"Mismatch {rawSum} vs {av.NetBalance}", $"AccId={av.AccountId}", "View_FinancialAccountDetails", "Critical", "Check CashTransactions sum"));

                    var stSw = Stopwatch.StartNew();
                    var stRes = await adminClient.GetAsync($"/api/reports/account-statement?accountId={av.AccountId}&fromDate={fromAll}&toDate={toAll}");
                    stSw.Stop();
                    reportBenchmarks.Add(new($"GET account-statement ({av.AccountName})", stSw.Elapsed.TotalMilliseconds, stRes.StatusCode.ToString()));
                    decimal stmtClose = JsonDocument.Parse(await stRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("closingBalanceInAccountCurrency").GetDecimal();
                    if (stmtClose != av.NetBalance)
                        bugs.Add(new("AccountStatement", "Phase13", $"Statement {stmtClose} vs View {av.NetBalance}", $"AccId={av.AccountId}", "ReportsRepository", "Critical", "Fix GetAccountStatementAsync"));
                }

                // 4) تدقيق كل الـ 100 عميل + سقف الائتمان
                var cIds = customers.Select(c => c.Id).ToList();
                var cViews = await db.ViewCustomerFullDetails.AsNoTracking().Where(v => cIds.Contains(v.CustomerId)).ToListAsync();
                foreach (var cv in cViews)
                {
                    decimal outSum = MoneyCalculator.RoundDecimal(await db.View_CustomerOutstandingInvoices.AsNoTracking().Where(o => o.CustomerID == cv.CustomerId).SumAsync(o => (decimal?)o.RemainingDebtYER) ?? 0m);
                    decimal exp = MoneyCalculator.RoundDecimal(cv.RemainingOpeningBalance + outSum);
                    custRows.Add(new(cv.Name, "YER", exp, cv.NetBalance));
                    if (cv.NetBalance > cv.CreditLimit)
                        bugs.Add(new("CreditLimit", "Phase13", $"Exceeded: {cv.NetBalance} > {cv.CreditLimit}", $"CustId={cv.CustomerId}", "PaymentProcessingService", "Critical", "Verify lock"));
                }

                // 5) تدقيق كل الـ 100 مورد عبر YER / SAR / USD
                var sIds = suppliers.Select(s => s.Id).ToList();
                var sViews = await db.ViewSupplierFullDetails.AsNoTracking().Where(v => sIds.Contains(v.SupplierID)).ToListAsync();
                foreach (var sv in sViews)
                {
                    decimal outSum = MoneyCalculator.RoundDecimal(await db.ViewSupplierOutstandingInvoices.AsNoTracking().Where(i => i.SupplierID == sv.SupplierID && i.CurrencyID == sv.CurrencyID).SumAsync(i => (decimal?)i.RemainingDebtAmount) ?? 0m);
                    decimal exp = MoneyCalculator.RoundDecimal(sv.RemainingOpeningBalance + outSum);
                    suppRows.Add(new(sv.Name, sv.CurrencyCode, exp, sv.NetBalance));
                }
            }

            // 6) فحص بقية التقارير الـ 11 ومطابقتها
            async Task<JsonElement> BenchAsync(string url)
            {
                var sw = Stopwatch.StartNew();
                var r = await adminClient.GetAsync(url);
                sw.Stop();
                string body = await r.Content.ReadAsStringAsync();
                reportBenchmarks.Add(new($"GET {url}", sw.Elapsed.TotalMilliseconds, r.StatusCode.ToString()));
                r.StatusCode.Should().Be(HttpStatusCode.OK, body);
                return JsonDocument.Parse(body).RootElement.GetProperty("data");
            }

            var sumMonth = await BenchAsync($"/api/reports/sales-summary?fromDate={fromAll}&toDate={toAll}&groupBy=Month");
            var pnl = await BenchAsync($"/api/reports/profit-and-loss?fromDate={fromAll}&toDate={toAll}");
            var byProd = await BenchAsync($"/api/reports/sales-by-product?fromDate={fromAll}&toDate={toAll}&pageSize=50");
            var byCat = await BenchAsync($"/api/reports/sales-by-category?fromDate={fromAll}&toDate={toAll}");
            var varianceRep = await BenchAsync($"/api/reports/cashier-variance?fromDate={fromAll}&toDate={toAll}");
            await BenchAsync($"/api/reports/audit-voids-and-returns?fromDate={fromAll}&toDate={toAll}");
            await BenchAsync("/api/reports/expiry-alerts?daysAhead=180&pageSize=50");
            await BenchAsync("/api/reports/low-stock-alerts?pageSize=50");

            decimal sumGP = sumMonth.GetProperty("grossProfitYER").GetDecimal();
            decimal pnlGP = pnl.GetProperty("grossProfitYER").GetDecimal();
            decimal pnlDmg = pnl.GetProperty("damagedReturnsLossYER").GetDecimal();
            decimal pnlNet = pnl.GetProperty("netProfitYER").GetDecimal();
            decimal netTax = pnl.GetProperty("netTaxLiabilityYER").GetDecimal();

            Check(MoneyCalculator.RoundDecimal(pnlGP - pnlDmg) == sumGP, "تطابق مجمل الربح بين SalesSummary و ProfitAndLoss");
            Check(byProd.GetProperty("totalGrossProfitYER").GetDecimal() == byCat.GetProperty("totalGrossProfitYER").GetDecimal(), "تطابق SalesByProduct مع SalesByCategory");
            Check(varianceRep.GetProperty("totalClosedPeriodsCount").GetInt32() >= 900, "تضمين الـ 900 وردية مغلقة في تقرير الفروقات");

            totalSw.Stop();
            GC.Collect();
            double memAfterMb = GC.GetTotalMemory(true) / (1024.0 * 1024.0);

            var reportData = new ThreeMonthReportData
            {
                Seed = seed,
                TotalDuration = totalSw.Elapsed,
                MemoryBeforeMb = memBeforeMb,
                MemoryAfterMb = memAfterMb,
                TotalAssertionsRun = checksRun,
                AssertionsPassed = checksPassed,
                AssertionsFailed = checksFailed,
                AssertionsSkipped = unsupportedFeatures.Count,
                UsersCount = 100,
                CustomersCount = 100,
                SuppliersCount = 100,
                ProductsCount = 1000,
                CategoriesCount = 100,
                PromotionsCount = promosCount,
                ShiftsCount = okShiftsClosed,
                SalesCount = okSales,
                PurchasesCount = okPurchases,
                CustomerReceiptsCount = okCustReceipts,
                SupplierPaymentsCount = okSuppPayments,
                ExpensesCount = okExpenses,
                TransfersCount = okTransfers,
                ExchangesCount = okExchanges,
                ReturnsCount = okReturns,
                CancellationsCount = okCancels,
                Errors500Count = errors500.Count,
                SalesLatency = salesLatency,
                PurchasesLatency = purchasesLatency,
                ExchangesLatency = exchangesLatency,
                FinancialRows = finRows,
                CustomerRows = custRows.Take(20).ToList(), // عرض عينة واضحة في Markdown بعد فحص الـ 100 جميعاً في الكود!
                SupplierRows = suppRows.Take(20).ToList(),
                InventoryCheckedPairs = invChecked,
                InventoryMismatches = invMismatches,
                NegativeStockRows = negStock,
                ZeroSumTransferMismatches = zeroSumMismatches,
                SalesSummaryGrossProfit = sumGP,
                PnlGrossProfit = pnlGP,
                PnlDamagedLoss = pnlDmg,
                PnlNetProfit = pnlNet,
                NetTaxLiability = netTax,
                ReportBenchmarks = reportBenchmarks,
                UnsupportedFeatures = unsupportedFeatures,
                Warnings = warnings,
                Bugs = bugs.ToList()
            };

            string reportPath = SimulationReportGenerator.WriteV11Report(reportData, FindSolutionRootDirectory());
            _output.WriteLine($"📄 v1.1 90-Day Report written to: {reportPath}");
            _output.WriteLine($"✅ 90-Day v1.1 PASSED in {totalSw.Elapsed.TotalMinutes:F2}m | Shifts={okShiftsClosed} | Sales={okSales:N0} | Purchases={okPurchases:N0} | Expenses={okExpenses} | Exchanges={okExchanges} | 500s={errors500.Count}");

            errors500.Should().BeEmpty();
            okShiftsClosed.Should().Be(900);
            okPurchases.Should().Be(1_001);
            okSales.Should().BeGreaterThanOrEqualTo(9_400);
            okCustReceipts.Should().BeGreaterThanOrEqualTo(30);
            okSuppPayments.Should().BeGreaterThanOrEqualTo(20);
            invMismatches.Should().Be(0);
            negStock.Should().Be(0);
            zeroSumMismatches.Should().Be(0);
            finRows.Should().OnlyContain(r => r.Diff == 0m);
            custRows.Should().OnlyContain(r => r.Diff == 0m);
            suppRows.Should().OnlyContain(r => r.Diff == 0m);
            bugs.Should().BeEmpty();
        }
        finally
        {
            foreach (var p in posClients) p.Client.Dispose();
        }
    }

    #region Helpers

    private static async Task ResetDatabaseForClean90DayRunAsync()
    {
        SimulationWebApplicationFactory.EnforceTestDatabaseOnlyGuard(SimulationWebApplicationFactory.SimulationConnectionString);

        await using var conn = new SqlConnection(SimulationWebApplicationFactory.SimulationConnectionString);
        await conn.OpenAsync();

        string sql = @"
            SET XACT_ABORT ON;
            BEGIN TRAN;
            IF OBJECT_ID('dbo.InventoryLogs', 'U') IS NOT NULL DISABLE TRIGGER ALL ON dbo.InventoryLogs;
            DELETE FROM dbo.PaymentAllocations;
            DELETE FROM dbo.CashTransactions;
            DELETE FROM dbo.PaymentBatches;
            DELETE FROM dbo.InventoryLogs;
            DELETE FROM dbo.InventoryBalances;
            DELETE FROM dbo.OrderReturnItems;
            DELETE FROM dbo.OrderReturns;
            DELETE FROM dbo.OrderDetails;
            DELETE FROM dbo.Orders;
            DELETE FROM dbo.PurchaseReturnItems;
            DELETE FROM dbo.PurchaseReturns;
            DELETE FROM dbo.PurchaseInvoiceDetails;
            DELETE FROM dbo.PurchaseInvoices;
            DELETE FROM dbo.TransferDetails;
            DELETE FROM dbo.TransferOrders;
            DELETE FROM dbo.Periods;
            DELETE FROM dbo.OpeningBalances;
            DELETE FROM dbo.PromotionItems;
            DELETE FROM dbo.PromotionRules;
            DELETE FROM dbo.Promotions;
            DELETE FROM dbo.ProductPriceHistory;
            DELETE FROM dbo.ProductUnits;
            DELETE FROM dbo.Products;
            DELETE FROM dbo.Customers;
            DELETE FROM dbo.Suppliers;
            DELETE FROM dbo.ExpenseCategories;
            DELETE FROM dbo.Categories;
            DELETE FROM dbo.FinancialAccounts WHERE AccountID <> 1 AND IsSystem = 0;
            DELETE FROM dbo.Registers WHERE RegisterID <> (SELECT MIN(RegisterID) FROM dbo.Registers);
            DELETE FROM dbo.Locations WHERE LocationID <> (SELECT MIN(LocationID) FROM dbo.Locations);
            UPDATE dbo.ExchangeRates SET CreatedBy = 1, UserModified = 1, DeactivatedByUserID = NULL WHERE CreatedBy <> 1 OR UserModified <> 1;
            UPDATE dbo.TaxRateHistory SET CreatedBy = 1, UserModified = 1, DeactivatedByUserID = NULL WHERE CreatedBy <> 1 OR UserModified <> 1;
            UPDATE dbo.TaxClasses SET CreatedBy = 1, UserModified = 1, DeactivatedByUserID = NULL WHERE CreatedBy <> 1 OR UserModified <> 1;
            UPDATE dbo.Locations SET CreatedBy = 1, UserModified = 1, DeactivatedByUserID = NULL WHERE CreatedBy <> 1 OR UserModified <> 1;
            UPDATE dbo.Registers SET CreatedBy = 1, UserModified = 1, DeactivatedByUserID = NULL WHERE CreatedBy <> 1 OR UserModified <> 1;
            UPDATE dbo.FinancialAccounts SET CreatedBy = 1, UserModified = 1, DeactivatedByUserID = NULL WHERE CreatedBy <> 1 OR UserModified <> 1;
            DELETE FROM dbo.UserRoles WHERE UserID > 1 OR RoleID > 5;
            DELETE FROM dbo.RolePermissions WHERE RoleID > 5;
            DELETE FROM dbo.Roles WHERE RoleID > 5;
            DELETE FROM dbo.Users WHERE UserID > 1;
            IF OBJECT_ID('dbo.InventoryLogs', 'U') IS NOT NULL ENABLE TRIGGER ALL ON dbo.InventoryLogs;
            ALTER SEQUENCE dbo.Seq_SalesReceipt RESTART WITH 1;
            ALTER SEQUENCE dbo.Seq_SalesReturnReceipt RESTART WITH 1;
            ALTER SEQUENCE dbo.Seq_TransferOrder RESTART WITH 1;
            ALTER SEQUENCE dbo.Seq_PurchaseInvoice RESTART WITH 1;
            ALTER SEQUENCE dbo.Seq_PurchaseReturn RESTART WITH 1;
            COMMIT TRAN;";

        await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 120 };
        await cmd.ExecuteNonQueryAsync();
    }

    private static string FindSolutionRootDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (dir.GetFiles("*.sln").Length > 0) return dir.FullName;
            dir = dir.Parent;
        }
        return AppContext.BaseDirectory;
    }

    private static async Task<int> PostAndExtractIdAsync(HttpClient client, string url, object payload)
    {
        var res = await client.PostAsJsonAsync(url, payload);
        var body = await res.Content.ReadAsStringAsync();
        res.IsSuccessStatusCode.Should().BeTrue($"فشل {url}: {body}");
        return ExtractId(body);
    }

    private static int ExtractId(string responseBody)
    {
        var data = JsonDocument.Parse(responseBody).RootElement.GetProperty("data");
        if (data.ValueKind == JsonValueKind.Number) return data.GetInt32();
        if (data.ValueKind == JsonValueKind.Object)
            foreach (var p in data.EnumerateObject())
                if (p.Name.EndsWith("Id", StringComparison.OrdinalIgnoreCase) && p.Value.ValueKind == JsonValueKind.Number)
                    return p.Value.GetInt32();
        throw new InvalidOperationException($"تعذر استخراج المعرف: {responseBody}");
    }

    private HttpClient CreateAnonymousClient() =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });

    private HttpClient CreateTokenClient(int userId, string username, List<string> permissions)
    {
        var client = CreateAnonymousClient();
        using var scope = _factory.Services.CreateScope();
        var jwtProvider = scope.ServiceProvider.GetRequiredService<IJwtProvider>();
        string token = jwtProvider.GenerateToken(new User { UserId = userId, Username = username, IsActive = true }, permissions);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    #endregion
}

