using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.IntegrationTests.Infrastructure;
using Application.Interfaces.Models;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace Api.IntegrationTests.Reports;

public class ReportsIntegrationTests : IntegrationTestBase
{
    public ReportsIntegrationTests(CustomWebApplicationFactory factory) : base(factory) { }

    // 1. يفحص حماية الأمان (401 بدون توكن، 403 بدون صلاحية) وValidationBehavior (400 عند تواريخ أو خيارات غير صالحة) على كل مسارات التقارير الأربعة
    [Fact]
    public async Task ReportsEndpoints_SecurityAndValidation_ShouldReturn401_403_And_400()
    {
        string qs = "?fromDate=2026-01-01&toDate=2026-01-31";

        // 1) 401 بدون توكن
        ClearAuth();
        (await Client.GetAsync($"/api/reports/sales-summary{qs}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await Client.GetAsync($"/api/reports/sales-by-product{qs}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await Client.GetAsync($"/api/reports/sales-by-category{qs}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await Client.GetAsync($"/api/reports/profit-and-loss{qs}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // 2) 403 بدون صلاحيات التقارير
        AuthenticateAs(1, "viewer", "VIEW_ORDERS");
        (await Client.GetAsync($"/api/reports/sales-summary{qs}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Client.GetAsync($"/api/reports/sales-by-product{qs}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Client.GetAsync($"/api/reports/sales-by-category{qs}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Client.GetAsync($"/api/reports/profit-and-loss{qs}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // 3) 400 عند تواريخ معكوسة أو خيارات فرز/تجميع غير صالحة
        AuthenticateAs(1, "manager",
            "VIEW_SALES_SUMMARY_REPORT", "VIEW_SALES_BY_PRODUCT_REPORT", "VIEW_PROFIT_AND_LOSS_REPORT");

        (await Client.GetAsync("/api/reports/sales-summary?fromDate=2026-05-10&toDate=2026-05-01")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.GetAsync("/api/reports/sales-summary?fromDate=2026-05-01&toDate=2026-05-10&groupBy=Weekly")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.GetAsync("/api/reports/sales-by-product?fromDate=2026-05-01&toDate=2026-05-10&sortBy=Bad")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.GetAsync("/api/reports/profit-and-loss?fromDate=2026-05-10&toDate=2026-05-01")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // 2. يفحص عمل المسارات الأربعة على نطاق تاريخ فارغ دون أي أخطاء null أو قسمة على صفر
    [Fact]
    public async Task ReportsEndpoints_WhenDateRangeHasNoData_ShouldReturn200WithZeroTotals()
    {
        AuthenticateAs(1, "manager",
            "VIEW_SALES_SUMMARY_REPORT", "VIEW_SALES_BY_PRODUCT_REPORT", "VIEW_PROFIT_AND_LOSS_REPORT");

        string emptyRange = "?fromDate=2015-01-01&toDate=2015-01-31";

        var summaryRes = await Client.GetAsync($"/api/reports/sales-summary{emptyRange}");
        summaryRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var summaryData = JsonDocument.Parse(await summaryRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        summaryData.GetProperty("totalOrdersCount").GetInt32().Should().Be(0);
        summaryData.GetProperty("netSalesBeforeTaxYER").GetDecimal().Should().Be(0m);
        summaryData.GetProperty("grossProfitYER").GetDecimal().Should().Be(0m);

        var prodRes = await Client.GetAsync($"/api/reports/sales-by-product{emptyRange}");
        prodRes.StatusCode.Should().Be(HttpStatusCode.OK);
        JsonDocument.Parse(await prodRes.Content.ReadAsStringAsync()).RootElement
            .GetProperty("data").GetProperty("totalProductsSoldCount").GetInt32().Should().Be(0);

        var catRes = await Client.GetAsync($"/api/reports/sales-by-category{emptyRange}");
        catRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var pnlRes = await Client.GetAsync($"/api/reports/profit-and-loss{emptyRange}");
        pnlRes.StatusCode.Should().Be(HttpStatusCode.OK);
        JsonDocument.Parse(await pnlRes.Content.ReadAsStringAsync()).RootElement
            .GetProperty("data").GetProperty("netProfitYER").GetDecimal().Should().Be(0m);
    }

    // 3. اختبار المطابقة المحاسبية الشاملة على SQL Server:
    //    بيع منتجين (4×A و 2×B) -> مرتجع (1 سليم + 1 تالف من A) -> مصروف (300) -> تسوية إتلاف سالبة (-1 من B) -> إغلاق وردية بعجز (-100)
    //    ثم فحص تطابق التقارير الأربعة كلها حتى آخر 0.01 ريال ومنع ازدواجية حساب التالف!
    [Fact]
    public async Task Reports_FullAccountingJourney_ShouldMatchSalesSummaryProductCategoryAndProfitAndLossExactly()
    {
        // Arrange: تجهيز منتجين بتكلفة معروفة (A: بيع 1000 / تكلفة 600، B: بيع 500 / تكلفة 300)
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);
            var category = await db.Categories.FirstAsync(c => c.IsActive);
            var taxClass = await db.TaxClasses.FirstAsync(t => t.IsActive);
            var returnReason = await db.InventoryReasons.FirstAsync(r => r.IsActive && r.IsSalesReturnAllowed);
            var adjReason = await db.InventoryReasons.FirstAsync(r => r.IsActive && r.IsAdjustmentAllowed);

            var expCat = await db.ExpenseCategories.FirstOrDefaultAsync(e => e.IsActive);
            if (expCat == null)
            {
                expCat = new ExpenseCategory
                {
                    Name = "كهرباء تقارير",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = user.UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = user.UserId
                };
                db.ExpenseCategories.Add(expCat);
            }

            var prodA = new Product { Name = $"منتج تقرير أ-{Guid.NewGuid():N}"[..24], CategoryId = category.CategoryId, TaxClassId = taxClass.TaxClassId, MinStockLevel = 1m, IsReturnable = true, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            var prodB = new Product { Name = $"منتج تقرير ب-{Guid.NewGuid():N}"[..24], CategoryId = category.CategoryId, TaxClassId = taxClass.TaxClassId, MinStockLevel = 1m, IsReturnable = true, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.Products.AddRange(prodA, prodB);
            await db.SaveChangesAsync();

            var unitA = new ProductUnit { ProductId = prodA.ProductId, UnitName = "حبة", Barcode = $"RA-{Guid.NewGuid():N}"[..16], PiecesPerUnit = 1m, CurrencyId = CurrencyConsts.YER, SalePrice = 1_000m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            var unitB = new ProductUnit { ProductId = prodB.ProductId, UnitName = "حبة", Barcode = $"RB-{Guid.NewGuid():N}"[..16], PiecesPerUnit = 1m, CurrencyId = CurrencyConsts.YER, SalePrice = 500m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.ProductUnits.AddRange(unitA, unitB);
            await db.SaveChangesAsync();

            // تاريخ التكلفة قبل يومين لضمان التقاطها كتاريخية عند التسوية الجردية
            db.ProductPriceHistories.AddRange(
                new ProductPriceHistory { UnitId = unitA.UnitId, EffectivePrice = 1_000m, EffectiveCost = 600m, ChangeDate = DateTime.UtcNow.AddDays(-2), IsCurrent = true, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId },
                new ProductPriceHistory { UnitId = unitB.UnitId, EffectivePrice = 500m, EffectiveCost = 300m, ChangeDate = DateTime.UtcNow.AddDays(-2), IsCurrent = true, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId });

            db.InventoryBalances.AddRange(
                new InventoryBalance { LocationId = register.LocationId, ProductId = prodA.ProductId, Quantity = 50m, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId },
                new InventoryBalance { LocationId = register.LocationId, ProductId = prodB.ProductId, Quantity = 50m, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId });

            await db.SaveChangesAsync();

            return new
            {
                user.UserId,
                user.Username,
                register.RegisterId,
                register.LocationId,
                category.CategoryId,
                ProdAId = prodA.ProductId,
                UnitAId = unitA.UnitId,
                ProdBId = prodB.ProductId,
                UnitBId = unitB.UnitId,
                ReturnReasonId = returnReason.ReasonTypeId,
                AdjReasonId = adjReason.ReasonTypeId,
                expCat.ExpenseCategoryId
            };
        });

        AuthenticateAs(seed.UserId, seed.Username,
            "OPEN_PERIOD", "CLOSE_PERIOD", "CREATE_ORDER", "CREATE_ORDER_RETURN",
            "CREATE_EXPENSE", "ADJUST_INVENTORY_STOCK",
            "VIEW_SALES_SUMMARY_REPORT", "VIEW_SALES_BY_PRODUCT_REPORT", "VIEW_PROFIT_AND_LOSS_REPORT");

        // 1) فتح وردية بـ 50,000 ريال
        var openRes = await Client.PostAsJsonAsync("/api/periods/open", new { RegisterId = seed.RegisterId, Name = "وردية التقارير", OpeningCashYER = 50_000m });
        openRes.StatusCode.Should().Be(HttpStatusCode.Created, await openRes.Content.ReadAsStringAsync());
        int periodId = JsonDocument.Parse(await openRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        // 2) فاتورة مبيعات كاش: 4 حبات من A (تكلفة 2,400) + 2 حبة من B (تكلفة 600) => إجمالي التكلفة = 3,000
        var orderRes = await Client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = periodId,
            CustomerId = (int?)null,
            Notes = "فاتورة اختبار التقارير",
            Details = new[]
            {
                new { UnitId = seed.UnitAId, Quantity = 4m },
                new { UnitId = seed.UnitBId, Quantity = 2m }
            },
            Payments = new[]
            {
                new { MethodId = PaymentMethodConsts.Cash, AccountId = SystemAccountConsts.MainCashAccountId, CurrencyId = CurrencyConsts.YER, Amount = 100_000m, ReferenceNumber = (string?)null, Notes = (string?)null }
            }
        });
        orderRes.IsSuccessStatusCode.Should().BeTrue(await orderRes.Content.ReadAsStringAsync());
        string receiptNo = JsonDocument.Parse(await orderRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        var orderTruth = await ExecuteDbContextAsync(async db =>
        {
            var o = await db.Orders.Include(x => x.OrderDetails).FirstAsync(x => x.ReceiptNumber == receiptNo);
            var detailA = o.OrderDetails.First(d => d.UnitId == seed.UnitAId);
            return new { o.OrderId, o.OrderDate, o.TotalAmountYer, o.TaxAmount, o.TotalCostYER, DetailAId = detailA.OrderDetailId, DetailATax = detailA.TaxAmountYer, DetailAQty = detailA.Quantity };
        });

        // 3) مرتجع مبيعات: إرجاع 2 حبة من A (1 سليمة + 1 تالفة!)
        var retRes = await Client.PostAsJsonAsync($"/api/orders/{orderTruth.OrderId}/returns", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = periodId,
            Notes = "مرتجع 1 سليم و 1 تالف",
            Items = new[] { new { OrderDetailId = orderTruth.DetailAId, QuantityReturned = 2m, DamagedQuantity = 1m, ReasonTypeId = seed.ReturnReasonId } }
        });
        retRes.StatusCode.Should().Be(HttpStatusCode.Created, await retRes.Content.ReadAsStringAsync());
        string returnNo = JsonDocument.Parse(await retRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        decimal returnTotalIncTax = await ExecuteDbContextAsync(async db =>
            (await db.OrderReturns.FirstAsync(r => r.ReturnNumber == returnNo)).TotalRefundAmount);

        // 4) مصروف كهرباء 300 ريال من الدرج
        var expRes = await Client.PostAsJsonAsync("/api/cashtransactions/expenses", new
        {
            ExpenseCategoryId = seed.ExpenseCategoryId,
            AccountId = SystemAccountConsts.MainCashAccountId,
            MethodId = PaymentMethodConsts.Cash,
            CurrencyId = CurrencyConsts.YER,
            OriginalAmount = 300m,
            ExchangeRate = 1m,
            PeriodId = periodId,
            ReferenceNumber = (string?)null,
            Notes = "كهرباء"
        });
        expRes.StatusCode.Should().Be(HttpStatusCode.Created, await expRes.Content.ReadAsStringAsync());

        // 5) تسوية جردية سالبة (-1 حبة من B -> خسارة جرد بتكلفتها التاريخية 300 ريال)
        var adjRes = await Client.PostAsJsonAsync("/api/inventory/adjust", new
        {
            LocationId = seed.LocationId,
            UnitId = seed.UnitBId,
            QuantityChange = -1m,
            ReasonTypeId = seed.AdjReasonId,
            Notes = "تالف جردي من B"
        });
        adjRes.StatusCode.Should().Be(HttpStatusCode.OK, await adjRes.Content.ReadAsStringAsync());

        // 6) إغلاق الوردية بعجز مقصود (-100 ريال)
        decimal expectedDrawerCash = MoneyCalculator.RoundDecimal(50_000m + orderTruth.TotalAmountYer - returnTotalIncTax - 300m);
        var closeRes = await Client.PostAsJsonAsync($"/api/periods/{periodId}/close", new
        {
            ActualCashYER = expectedDrawerCash - 100m,
            ClosingNotes = "عجز 100 ريال"
        });
        closeRes.StatusCode.Should().Be(HttpStatusCode.OK, await closeRes.Content.ReadAsStringAsync());

        // نطاق زمني واسع بيوم قبل ويوم بعد لتجنب فروقات منتصف الليل بين UTC وتوقيت اليمن
        string fromStr = orderTruth.OrderDate.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string toStr = orderTruth.OrderDate.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        // الحسابات المرجعية المتوقعة بدقة رياضية:
        decimal expectedGrossBeforeTax = MoneyCalculator.RoundDecimal(orderTruth.TotalAmountYer - orderTruth.TaxAmount);
        decimal expectedReturnedTax = MoneyCalculator.RoundDecimal(orderTruth.DetailATax * (2m / orderTruth.DetailAQty));
        decimal expectedReturnsBeforeTax = MoneyCalculator.RoundDecimal(returnTotalIncTax - expectedReturnedTax);
        decimal expectedNetSalesBeforeTax = MoneyCalculator.RoundDecimal(expectedGrossBeforeTax - expectedReturnsBeforeTax);

        // Act & Assert 1: ملخص المبيعات (Day + Month)
        var summaryDayRes = await Client.GetAsync($"/api/reports/sales-summary?fromDate={fromStr}&toDate={toStr}&groupBy=Day&locationId={seed.LocationId}");
        summaryDayRes.StatusCode.Should().Be(HttpStatusCode.OK, await summaryDayRes.Content.ReadAsStringAsync());
        var sumDay = JsonDocument.Parse(await summaryDayRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");

        sumDay.GetProperty("totalOrdersCount").GetInt32().Should().Be(1);
        sumDay.GetProperty("totalReturnsCount").GetInt32().Should().Be(1);
        sumDay.GetProperty("grossSalesBeforeTaxYER").GetDecimal().Should().Be(expectedGrossBeforeTax);
        sumDay.GetProperty("returnsBeforeTaxYER").GetDecimal().Should().Be(expectedReturnsBeforeTax);
        sumDay.GetProperty("netSalesBeforeTaxYER").GetDecimal().Should().Be(expectedNetSalesBeforeTax);
        sumDay.GetProperty("grossCostOfGoodsSoldYER").GetDecimal().Should().Be(3_000m);
        sumDay.GetProperty("restockedReturnsCostYER").GetDecimal().Should().Be(600m); // 1 حبة سليمة من A
        sumDay.GetProperty("damagedReturnsCostYER").GetDecimal().Should().Be(600m);   // 1 حبة تالفة من A
        sumDay.GetProperty("netCostOfGoodsSoldYER").GetDecimal().Should().Be(2_400m); // 3000 - 600
        decimal summaryGrossProfit = sumDay.GetProperty("grossProfitYER").GetDecimal();
        summaryGrossProfit.Should().Be(MoneyCalculator.RoundDecimal(expectedNetSalesBeforeTax - 2_400m));

        // التحقق من تطابق تجميع Month مع Day
        var summaryMonthRes = await Client.GetAsync($"/api/reports/sales-summary?fromDate={fromStr}&toDate={toStr}&groupBy=Month&locationId={seed.LocationId}");
        summaryMonthRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var sumMonth = JsonDocument.Parse(await summaryMonthRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        sumMonth.GetProperty("grossProfitYER").GetDecimal().Should().Be(summaryGrossProfit);

        // Act & Assert 2: المبيعات والأرباح حسب الصنف
        var byProdRes = await Client.GetAsync($"/api/reports/sales-by-product?fromDate={fromStr}&toDate={toStr}&locationId={seed.LocationId}&sortBy=Revenue");
        byProdRes.StatusCode.Should().Be(HttpStatusCode.OK, await byProdRes.Content.ReadAsStringAsync());
        var byProd = JsonDocument.Parse(await byProdRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");

        byProd.GetProperty("totalProductsSoldCount").GetInt32().Should().Be(2);
        byProd.GetProperty("totalNetCostYER").GetDecimal().Should().Be(2_400m);
        var prodItems = byProd.GetProperty("pagedItems").GetProperty("items").EnumerateArray().ToList();
        var itemA = prodItems.Single(x => x.GetProperty("productId").GetInt32() == seed.ProdAId);
        itemA.GetProperty("soldBaseQuantity").GetDecimal().Should().Be(4m);
        itemA.GetProperty("returnedGoodBaseQuantity").GetDecimal().Should().Be(1m);
        itemA.GetProperty("returnedDamagedBaseQuantity").GetDecimal().Should().Be(1m);
        itemA.GetProperty("netSoldBaseQuantity").GetDecimal().Should().Be(2m);
        itemA.GetProperty("netCostYER").GetDecimal().Should().Be(1_800m); // 4*600 - 1*600

        // Act & Assert 3: المبيعات والأرباح حسب القسم
        var byCatRes = await Client.GetAsync($"/api/reports/sales-by-category?fromDate={fromStr}&toDate={toStr}&locationId={seed.LocationId}&sortBy=Profit");
        byCatRes.StatusCode.Should().Be(HttpStatusCode.OK, await byCatRes.Content.ReadAsStringAsync());
        var byCat = JsonDocument.Parse(await byCatRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        byCat.GetProperty("totalNetSalesBeforeTaxYER").GetDecimal().Should().Be(byProd.GetProperty("totalNetSalesBeforeTaxYER").GetDecimal());
        byCat.GetProperty("totalGrossProfitYER").GetDecimal().Should().Be(byProd.GetProperty("totalGrossProfitYER").GetDecimal());

        // Act & Assert 4: قائمة الدخل المبسطة (Profit & Loss) — مع فحص منع ازدواجية التالف والمطابقة الكاملة!
        var pnlRes = await Client.GetAsync($"/api/reports/profit-and-loss?fromDate={fromStr}&toDate={toStr}&locationId={seed.LocationId}");
        pnlRes.StatusCode.Should().Be(HttpStatusCode.OK, await pnlRes.Content.ReadAsStringAsync());
        var pnl = JsonDocument.Parse(await pnlRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");

        pnl.GetProperty("netRevenueYER").GetDecimal().Should().Be(expectedNetSalesBeforeTax);
        pnl.GetProperty("salesCostYER").GetDecimal().Should().Be(3_000m);
        pnl.GetProperty("returnedItemsTotalCostYER").GetDecimal().Should().Be(1_200m);   // 2 * 600
        pnl.GetProperty("operatingCostOfGoodsSoldYER").GetDecimal().Should().Be(1_800m); // 3000 - 1200

        decimal pnlGrossProfit = pnl.GetProperty("grossProfitYER").GetDecimal();
        decimal pnlDamagedLoss = pnl.GetProperty("damagedReturnsLossYER").GetDecimal();
        pnlDamagedLoss.Should().Be(600m);

        // 🌟 اختبار منع الازدواجية الذهبي: مجمل الربح التشغيلي - خسارة التالف يساوي تماماً مجمل الربح في ملخص المبيعات!
        (pnlGrossProfit - pnlDamagedLoss).Should().Be(summaryGrossProfit);

        pnl.GetProperty("totalOperatingExpensesYER").GetDecimal().Should().Be(300m);
        pnl.GetProperty("inventoryNegativeAdjustmentsLossYER").GetDecimal().Should().Be(300m); // 1 حبة B بتكلفة 300
        pnl.GetProperty("inventoryPositiveAdjustmentsGainYER").GetDecimal().Should().Be(0m);
        pnl.GetProperty("periodCashVarianceNetYER").GetDecimal().Should().Be(-100m);

        // صافي الربح النهائي الدقيق = مجمل الربح التشغيلي - 300 مصروف - 600 تالف مرتجع - 300 جرد سالب - 100 عجز وردية
        decimal expectedNetProfit = MoneyCalculator.RoundDecimal(pnlGrossProfit - 300m - 600m - 300m - 100m);
        pnl.GetProperty("netProfitYER").GetDecimal().Should().Be(expectedNetProfit);
    }

    // 4. يفحص كشوف الحسابات الثلاثة (عميل، مورد متعدد العملات، وحساب بنكي) ويؤكد تطابق الرصيد الختامي 100% مع الـ 3 SQL Views الحقيقية
    [Fact]
    public async Task StatementReports_CustomerSupplierAndAccount_ShouldMatchSqlViewsToTheLastFils()
    {
        // Arrange: تجهيز عميل + رصيد افتتاحي، مورد + رصيد افتتاحي، بنك، وصنف
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);
            var category = await db.Categories.FirstAsync(c => c.IsActive);
            var taxClass = await db.TaxClasses.FirstAsync(t => t.IsActive);
            var invType = await db.PurchaseInvoiceTypes.FirstAsync(t => t.IsActive);
            var returnReason = await db.InventoryReasons.FirstAsync(r => r.IsActive && r.IsSalesReturnAllowed);

            var customer = new Customer
            {
                Name = $"عميل كشف {Guid.NewGuid():N}"[..24],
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

            var supplier = new Supplier
            {
                Name = $"مورد كشف {Guid.NewGuid():N}"[..24],
                Phone = $"77{Random.Shared.Next(1000000, 9999999)}",
                DefaultCurrencyId = CurrencyConsts.YER,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.Suppliers.Add(supplier);

            var bank = new FinancialAccount
            {
                AccountName = $"بنك كشف {Guid.NewGuid():N}"[..22],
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

            var prod = new Product { Name = $"صنف كشف {Guid.NewGuid():N}"[..24], CategoryId = category.CategoryId, TaxClassId = taxClass.TaxClassId, MinStockLevel = 1m, IsReturnable = true, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.Products.Add(prod);
            await db.SaveChangesAsync();

            var unit = new ProductUnit { ProductId = prod.ProductId, UnitName = "حبة", Barcode = $"ST-{Guid.NewGuid():N}"[..16], PiecesPerUnit = 1m, CurrencyId = CurrencyConsts.YER, SalePrice = 1_000m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.ProductUnits.Add(unit);
            await db.SaveChangesAsync();

            db.ProductPriceHistories.Add(new ProductPriceHistory { UnitId = unit.UnitId, EffectivePrice = 1_000m, EffectiveCost = 600m, ChangeDate = DateTime.UtcNow.AddDays(-2), IsCurrent = true, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId });
            db.InventoryBalances.Add(new InventoryBalance { LocationId = register.LocationId, ProductId = prod.ProductId, Quantity = 50m, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId });

            // رصيد افتتاحي للعميل 5,000 قبل يومين، وللمورد 8,000 قبل يومين
            db.OpeningBalances.AddRange(
                new OpeningBalance { CustomerId = customer.CustomerId, CurrencyId = CurrencyConsts.YER, Amount = 5_000m, IsActive = true, CreatedAt = DateTime.UtcNow.AddDays(-2), CreatedBy = user.UserId, LastModified = DateTime.UtcNow.AddDays(-2), UserModified = user.UserId },
                new OpeningBalance { SupplierId = supplier.SupplierId, CurrencyId = CurrencyConsts.YER, Amount = 8_000m, IsActive = true, CreatedAt = DateTime.UtcNow.AddDays(-2), CreatedBy = user.UserId, LastModified = DateTime.UtcNow.AddDays(-2), UserModified = user.UserId });

            await db.SaveChangesAsync();

            return new
            {
                user.UserId,
                user.Username,
                register.RegisterId,
                register.LocationId,
                customer.CustomerId,
                supplier.SupplierId,
                BankId = bank.AccountId,
                unit.UnitId,
                invType.InvoiceTypeId,
                ReturnReasonId = returnReason.ReasonTypeId
            };
        });

        AuthenticateAs(seed.UserId, seed.Username,
            "OPEN_PERIOD", "CREATE_ORDER", "CREATE_ORDER_RETURN", "CREATE_CUSTOMER_RECEIPT",
            "CREATE_PURCHASE_INVOICE", "RECORD_CAPITAL_MOVEMENT",
            "VIEW_CUSTOMER_STATEMENT_REPORT", "VIEW_SUPPLIER_STATEMENT_REPORT", "VIEW_ACCOUNT_STATEMENT_REPORT");

        // فتح وردية + تمويل البنك بـ 100,000
        var openRes = await Client.PostAsJsonAsync("/api/periods/open", new { RegisterId = seed.RegisterId, Name = "وردية الكشوف", OpeningCashYER = 20_000m });
        openRes.StatusCode.Should().Be(HttpStatusCode.Created);
        int periodId = JsonDocument.Parse(await openRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        var fundBank = await Client.PostAsJsonAsync("/api/cashtransactions/capital", new
        {
            AccountId = seed.BankId,
            MethodId = PaymentMethodConsts.BankTransfer,
            CurrencyId = CurrencyConsts.YER,
            OriginalAmount = 100_000m,
            ExchangeRate = 1m,
            IsDeposit = true,
            PeriodId = (int?)null,
            ReferenceNumber = $"FB-{Guid.NewGuid():N}"[..14],
            Notes = "تمويل البنك"
        });
        fundBank.StatusCode.Should().Be(HttpStatusCode.Created);

        // 1) فاتورة مبيعات آجلة للعميل (3 حبات) + مرتجع (1 حبة) + سند قبض (2,000 ريال) للبنك
        var orderRes = await Client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = periodId,
            CustomerId = seed.CustomerId,
            Notes = "مبيعات كشف",
            Details = new[] { new { UnitId = seed.UnitId, Quantity = 3m } },
            Payments = (object?)null
        });
        orderRes.IsSuccessStatusCode.Should().BeTrue(await orderRes.Content.ReadAsStringAsync());
        string recNo = JsonDocument.Parse(await orderRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        var ord = await ExecuteDbContextAsync(async db =>
        {
            var o = await db.Orders.Include(x => x.OrderDetails).FirstAsync(x => x.ReceiptNumber == recNo);
            return new { o.OrderId, o.OrderDate, DetailId = o.OrderDetails.First().OrderDetailId };
        });

        (await Client.PostAsJsonAsync($"/api/orders/{ord.OrderId}/returns", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = periodId,
            Notes = "مرتجع كشف",
            Items = new[] { new { OrderDetailId = ord.DetailId, QuantityReturned = 1m, DamagedQuantity = 0m, ReasonTypeId = seed.ReturnReasonId } }
        })).StatusCode.Should().Be(HttpStatusCode.Created);

        (await Client.PostAsJsonAsync($"/api/customers/{seed.CustomerId}/receipts", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = periodId,
            Notes = "قبض كشف",
            Payments = new[] { new { MethodId = PaymentMethodConsts.BankTransfer, AccountId = seed.BankId, CurrencyId = CurrencyConsts.YER, Amount = 2_000m, ReferenceNumber = $"CR-{Guid.NewGuid():N}"[..14] } },
            SpecificInvoiceIdsToPay = Array.Empty<int>()
        })).StatusCode.Should().Be(HttpStatusCode.OK);

        // 2) فاتورة مشتريات من المورد بدفعة جزئية 3,000 من البنك
        var purRes = await Client.PostAsJsonAsync("/api/Purchases", new
        {
            IdempotencyKey = Guid.NewGuid(),
            InvoiceTypeId = seed.InvoiceTypeId,
            SupplierId = seed.SupplierId,
            LocationId = seed.LocationId,
            PeriodId = (int?)null,
            CurrencyId = CurrencyConsts.YER,
            ExchangeRate = 1m,
            SupplierInvoiceNo = "SUP-INV-1",
            Notes = "مشتريات كشف",
            Items = new[] { new { UnitId = seed.UnitId, Quantity = 10m, BonusQuantity = 0m, UnitPrice = 600m, DiscountAmount = 0m, ExpiryDate = (DateTime?)null } },
            Payments = new[] { new { MethodId = PaymentMethodConsts.BankTransfer, AccountId = seed.BankId, Amount = 3_000m, ReferenceNumber = $"SP-{Guid.NewGuid():N}"[..14] } }
        });
        purRes.StatusCode.Should().Be(HttpStatusCode.Created, await purRes.Content.ReadAsStringAsync());

        // استعلام الكشوف الثلاثة (بداية من أمس -> فيظهر الرصيد الافتتاحي قبل يومين في OpeningBalanceBeforePeriod!)
        string fromStr = ord.OrderDate.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string toStr = ord.OrderDate.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        // Assert 1: كشف حساب العميل يطابق View_CustomerFullDetails بدقة 100%!
        var custStmtRes = await Client.GetAsync($"/api/reports/customer-statement?customerId={seed.CustomerId}&fromDate={fromStr}&toDate={toStr}");
        custStmtRes.StatusCode.Should().Be(HttpStatusCode.OK, await custStmtRes.Content.ReadAsStringAsync());
        var custStmt = JsonDocument.Parse(await custStmtRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");

        custStmt.GetProperty("openingBalanceBeforePeriodYER").GetDecimal().Should().Be(5_000m);
        custStmt.GetProperty("lines").GetArrayLength().Should().Be(3); // فاتورة + مرتجع + سند قبض

        // Assert 2: كشف حساب المورد يطابق View_SupplierFullDetails بدقة 100%!
        var suppStmtRes = await Client.GetAsync($"/api/reports/supplier-statement?supplierId={seed.SupplierId}&currencyId=1&fromDate={fromStr}&toDate={toStr}");
        suppStmtRes.StatusCode.Should().Be(HttpStatusCode.OK, await suppStmtRes.Content.ReadAsStringAsync());
        var suppStmt = JsonDocument.Parse(await suppStmtRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");

        suppStmt.GetProperty("openingBalanceBeforePeriod").GetDecimal().Should().Be(8_000m);
        suppStmt.GetProperty("lines").GetArrayLength().Should().Be(2); // فاتورة شراء + دفعة فورية

        // Assert 3: كشف حركة البنك يطابق View_FinancialAccountDetails بدقة 100%! (100,000 + 2,000 - 3,000 = 99,000)
        var accStmtRes = await Client.GetAsync($"/api/reports/account-statement?accountId={seed.BankId}&fromDate={fromStr}&toDate={toStr}");
        accStmtRes.StatusCode.Should().Be(HttpStatusCode.OK, await accStmtRes.Content.ReadAsStringAsync());
        var accStmt = JsonDocument.Parse(await accStmtRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");

        accStmt.GetProperty("closingBalanceYER").GetDecimal().Should().Be(99_000m);
        accStmt.GetProperty("lines").GetArrayLength().Should().Be(3); // تمويل + قبض عميل + دفع مورد

        // المطابقة الصارمة مع SQL Views الحقيقية في قاعدة البيانات!
        await ExecuteDbContextAsync(async db =>
        {
            var custView = await db.ViewCustomerFullDetails.FirstAsync(v => v.CustomerId == seed.CustomerId);
            custStmt.GetProperty("closingBalanceYER").GetDecimal().Should().Be(custView.NetBalance);

            var suppView = await db.ViewSupplierFullDetails.FirstAsync(v => v.SupplierID == seed.SupplierId && v.CurrencyID == CurrencyConsts.YER);
            suppStmt.GetProperty("closingBalance").GetDecimal().Should().Be(suppView.NetBalance);

            var accView = await db.ViewFinancialAccountDetails.FirstAsync(v => v.AccountId == seed.BankId);
            accStmt.GetProperty("closingBalanceYER").GetDecimal().Should().Be(accView.NetBalance);
        });

        // فحص 404 لمعرف غير موجود
        (await Client.GetAsync($"/api/reports/customer-statement?customerId=999999&fromDate={fromStr}&toDate={toStr}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Client.GetAsync($"/api/reports/supplier-statement?supplierId=999999&fromDate={fromStr}&toDate={toStr}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Client.GetAsync($"/api/reports/account-statement?accountId=999999&fromDate={fromStr}&toDate={toStr}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // 5. يفحص التقارير التشغيلية الأربعة: فروقات الكاشيرات (عجز -500)، الرقابة (فاتورة ملغاة + مرتجع)، قريبة انتهاء الصلاحية (CRITICAL)، والنواقص مع آخر مورد
    [Fact]
    public async Task OperationalReports_VarianceAuditExpiryAndLowStock_ShouldReturnAccurateResultsOnSql()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);
            var category = await db.Categories.FirstAsync(c => c.IsActive);
            var taxClass = await db.TaxClasses.FirstAsync(t => t.IsActive);
            var invType = await db.PurchaseInvoiceTypes.FirstAsync(t => t.IsActive);
            var returnReason = await db.InventoryReasons.FirstAsync(r => r.IsActive && r.IsSalesReturnAllowed);

            var supplier = new Supplier
            {
                Name = $"مورد تنبيهات {Guid.NewGuid():N}"[..22],
                Phone = $"77{Random.Shared.Next(1000000, 9999999)}",
                DefaultCurrencyId = CurrencyConsts.YER,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.Suppliers.Add(supplier);

            // صنف حده الأدنى 10 ورصيده سيكون 4 (ناقص!) وله دفعة شراء تنتهي بعد 10 أيام (CRITICAL)
            var prod = new Product
            {
                Name = $"زبادي تنبيه {Guid.NewGuid():N}"[..22],
                CategoryId = category.CategoryId,
                TaxClassId = taxClass.TaxClassId,
                MinStockLevel = 10m,
                IsReturnable = true,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.Products.Add(prod);
            await db.SaveChangesAsync();

            var unit = new ProductUnit
            {
                ProductId = prod.ProductId,
                UnitName = "حبة",
                Barcode = $"OP-{Guid.NewGuid():N}"[..16],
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
                ChangeDate = DateTime.UtcNow.AddDays(-2),
                IsCurrent = true,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            });

            // إدخال فاتورة شراء بتاريخ صلاحية بعد 10 أيام (CRITICAL) ورصيد 4 حبات (تحت الحد الأدنى 10!)
            var purInvoice = new PurchaseInvoice
            {
                InvoiceNumber = $"PUR-T-{Guid.NewGuid():N}"[..16],
                IdempotencyKey = Guid.NewGuid(),
                LocationId = register.LocationId,
                InvoiceTypeId = invType.InvoiceTypeId,
                PaymentStatusId = PaymentStatusConsts.Credit,
                SupplierId = supplier.SupplierId,
                CurrencyId = CurrencyConsts.YER,
                InvoiceDate = DateTime.UtcNow,
                ExchangeRate = 1m,
                DiscountAmount = 0m,
                TaxAmount = 0m,
                TotalAmount = 3_000m,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            purInvoice.PurchaseInvoiceDetails.Add(new PurchaseInvoiceDetail
            {
                UnitId = unit.UnitId,
                Quantity = 10m,
                BonusQuantity = 0m,
                UnitPrice = 300m,
                DiscountAmount = 0m,
                ExpiryDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10)),
                TaxPercentage = 0m,
                TaxAmountYer = 0m,
                SubTotalBaseYer = 3_000m,
                PiecesPerUnitSnapshot = 1m,
                TaxAmountOriginal = 0m,
                SubTotalOriginal = 3_000m,
                EffectiveUnitCostYer = 300m,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            });
            db.PurchaseInvoices.Add(purInvoice);

            db.InventoryBalances.Add(new InventoryBalance
            {
                LocationId = register.LocationId,
                ProductId = prod.ProductId,
                Quantity = 6m, // بعد بيع 2 حبة سيصبح 4 (أقل من MinStockLevel = 10)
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
                register.RegisterId,
                register.LocationId,
                prod.ProductId,
                unit.UnitId,
                supplier.SupplierId,
                SupplierName = supplier.Name,
                ReturnReasonId = returnReason.ReasonTypeId
            };
        });

        AuthenticateAs(seed.UserId, seed.Username,
            "OPEN_PERIOD", "CLOSE_PERIOD", "CREATE_ORDER", "CANCEL_ORDER", "CREATE_ORDER_RETURN",
            "VIEW_CASHIER_VARIANCE_REPORT", "VIEW_AUDIT_REPORTS", "VIEW_INVENTORY_REPORTS");

        // فتح وردية + فاتورتان (إحداهما تُلغى والأخرى يُعمل عليها مرتجع) + إغلاق الوردية بعجز -500
        var openRes = await Client.PostAsJsonAsync("/api/periods/open", new { RegisterId = seed.RegisterId, Name = "وردية تشغيلية", OpeningCashYER = 10_000m });
        openRes.StatusCode.Should().Be(HttpStatusCode.Created);
        int periodId = JsonDocument.Parse(await openRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        var o1Res = await Client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = periodId,
            CustomerId = (int?)null,
            Notes = "فاتورة ستُلغى",
            Details = new[] { new { UnitId = seed.UnitId, Quantity = 1m } },
            Payments = new[] { new { MethodId = PaymentMethodConsts.Cash, AccountId = 1, CurrencyId = 1, Amount = 5_000m, ReferenceNumber = (string?)null, Notes = (string?)null } }
        });
        string r1 = JsonDocument.Parse(await o1Res.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        var o2Res = await Client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = periodId,
            CustomerId = (int?)null,
            Notes = "فاتورة مرتجع",
            Details = new[] { new { UnitId = seed.UnitId, Quantity = 3m } },
            Payments = new[] { new { MethodId = PaymentMethodConsts.Cash, AccountId = 1, CurrencyId = 1, Amount = 10_000m, ReferenceNumber = (string?)null, Notes = (string?)null } }
        });
        string r2 = JsonDocument.Parse(await o2Res.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        var orderIds = await ExecuteDbContextAsync(async db =>
        {
            var ord1 = await db.Orders.FirstAsync(o => o.ReceiptNumber == r1);
            var ord2 = await db.Orders.Include(o => o.OrderDetails).FirstAsync(o => o.ReceiptNumber == r2);
            return new { Order1Id = ord1.OrderId, Order2Id = ord2.OrderId, Order2Date = ord2.OrderDate, Detail2Id = ord2.OrderDetails.First().OrderDetailId, Order2Total = ord2.TotalAmountYer };
        });

        // إلغاء الفاتورة 1 + مرتجع 1 حبة من الفاتورة 2 (الرصيد يصير 6 - 3 + 1 = 4 < 10!)
        (await Client.PutAsJsonAsync($"/api/orders/{orderIds.Order1Id}/cancel", new { Reason = "خطأ إدخال" })).StatusCode.Should().Be(HttpStatusCode.OK);
        var retRes = await Client.PostAsJsonAsync($"/api/orders/{orderIds.Order2Id}/returns", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = periodId,
            Notes = "مرتجع رقابي",
            Items = new[] { new { OrderDetailId = orderIds.Detail2Id, QuantityReturned = 1m, DamagedQuantity = 0m, ReasonTypeId = seed.ReturnReasonId } }
        });
        retRes.StatusCode.Should().Be(HttpStatusCode.Created);
        string retNo = JsonDocument.Parse(await retRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;
        decimal retAmt = await ExecuteDbContextAsync(async db => (await db.OrderReturns.FirstAsync(r => r.ReturnNumber == retNo)).TotalRefundAmount);

        decimal expectedCash = MoneyCalculator.RoundDecimal(10_000m + orderIds.Order2Total - retAmt);
        (await Client.PostAsJsonAsync($"/api/periods/{periodId}/close", new { ActualCashYER = expectedCash - 500m, ClosingNotes = "عجز 500" }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        string fromStr = orderIds.Order2Date.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string toStr = orderIds.Order2Date.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        // 1) فحص تقرير فروقات الكاشيرات
        var varRes = await Client.GetAsync($"/api/reports/cashier-variance?fromDate={fromStr}&toDate={toStr}&locationId={seed.LocationId}");
        varRes.StatusCode.Should().Be(HttpStatusCode.OK, await varRes.Content.ReadAsStringAsync());
        var varData = JsonDocument.Parse(await varRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        varData.GetProperty("shortagePeriodsCount").GetInt32().Should().Be(1);
        varData.GetProperty("totalShortageYER").GetDecimal().Should().Be(500m);
        varData.GetProperty("netVarianceYER").GetDecimal().Should().Be(-500m);

        // 2) فحص تقرير الرقابة والإلغاءات
        var auditRes = await Client.GetAsync($"/api/reports/audit-voids-and-returns?fromDate={fromStr}&toDate={toStr}&locationId={seed.LocationId}");
        auditRes.StatusCode.Should().Be(HttpStatusCode.OK, await auditRes.Content.ReadAsStringAsync());
        var auditData = JsonDocument.Parse(await auditRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        auditData.GetProperty("cancelledOrdersCount").GetInt32().Should().Be(1);
        auditData.GetProperty("orderReturnsCount").GetInt32().Should().Be(1);

        // 3) فحص تقرير قريبة انتهاء الصلاحية (daysAhead=30 -> يظهر صنفنا بـ CRITICAL)
        var expRes = await Client.GetAsync($"/api/reports/expiry-alerts?daysAhead=30&locationId={seed.LocationId}&onlyInStock=true");
        expRes.StatusCode.Should().Be(HttpStatusCode.OK, await expRes.Content.ReadAsStringAsync());
        var expData = JsonDocument.Parse(await expRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        expData.GetProperty("criticalCount").GetInt32().Should().BeGreaterThanOrEqualTo(1);
        var expItems = expData.GetProperty("pagedItems").GetProperty("items").EnumerateArray().ToList();
        expItems.Should().Contain(x => x.GetProperty("productId").GetInt32() == seed.ProductId && x.GetProperty("alertStatus").GetString() == "CRITICAL");

        // 4) فحص تقرير النواقص وإعادة الطلب (يظهر صنفنا برصيد 4 < 10 ونقص 6 وآخر مورد معروف!)
        JsonElement? lowProd = null;
        int page = 1;
        while (lowProd == null)
        {
            var lowRes = await Client.GetAsync($"/api/reports/low-stock-alerts?locationId={seed.LocationId}&pageNumber={page}&pageSize=100");
            lowRes.StatusCode.Should().Be(HttpStatusCode.OK, await lowRes.Content.ReadAsStringAsync());
            var lowData = JsonDocument.Parse(await lowRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
            var paged = lowData.GetProperty("pagedItems");
            var items = paged.GetProperty("items").EnumerateArray().ToList();

            var match = items.FirstOrDefault(x => x.GetProperty("productId").GetInt32() == seed.ProductId);
            if (match.ValueKind != JsonValueKind.Undefined)
            {
                lowProd = match;
                break;
            }

            int totalCount = paged.GetProperty("totalCount").GetInt32();
            if (page * 100 >= totalCount || items.Count == 0)
                break;
            page++;
        }

        lowProd.Should().NotBeNull("يجب أن يظهر المنتج ذو الرصيد 4 والحد الأدنى 10 ضمن تقرير النواقص");
        lowProd!.Value.GetProperty("currentStockBaseQty").GetDecimal().Should().Be(4m);
        lowProd!.Value.GetProperty("shortageQty").GetDecimal().Should().Be(6m);
        lowProd!.Value.GetProperty("lastSupplierName").GetString().Should().Be(seed.SupplierName);
    }
}