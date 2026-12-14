using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.IntegrationTests.Infrastructure;
using Domain.Constants;
using Domain.Entities;
using System.Globalization;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Api.IntegrationTests.Queries;

public class QueryFiltersIntegrationTests : IntegrationTestBase
{
    public QueryFiltersIntegrationTests(CustomWebApplicationFactory factory) : base(factory) { }
    private static DateTime YemenNow => DateTime.UtcNow.AddHours(3);

    // 1. اختبار كل فلاتر GetOrdersPaged و GetOrderReturnsPaged و GetOrderDetails (searchTerm, fromDate, toDate, paymentStatusId, isActive, pagination)
    [Fact]
    public async Task OrdersAndReturnsQueries_WithAllOptionalFiltersAndPagination_ShouldTranslateAndFilterAccurately()
    {

        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);
            var unit = await db.ProductUnits.Include(u => u.Product).FirstAsync(u => u.IsActive && u.Product.IsActive && u.SalePrice > 0);
            if (!unit.Product.IsReturnable) unit.Product.IsReturnable = true;

            if (!await db.ProductPriceHistories.AnyAsync(p => p.UnitId == unit.UnitId && p.IsCurrent && p.IsActive && p.EffectiveCost > 0))
            {
                db.ProductPriceHistories.Add(new ProductPriceHistory
                {
                    UnitId = unit.UnitId,
                    EffectivePrice = unit.SalePrice,
                    EffectiveCost = Math.Max(1m, unit.SalePrice / 2m),
                    ChangeDate = DateTime.UtcNow.AddDays(-1),
                    IsCurrent = true,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = user.UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = user.UserId
                });
            }

            var period = new Period { RegisterId = register.RegisterId, Name = "وردية فلاتر", StartDate = DateTime.UtcNow.AddHours(-1), OpenedByUserId = user.UserId, OpeningCashYer = 5_000m, IsClosed = false, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.Periods.Add(period);
            db.InventoryBalances.Add(new InventoryBalance { LocationId = register.LocationId, ProductId = unit.ProductId, Quantity = Math.Round(50m * unit.PiecesPerUnit, 3), CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId });
            await db.SaveChangesAsync();

            return new { user.UserId, user.Username, register.LocationId, period.PeriodId, unit.UnitId };
        });

        AuthenticateAs(seed.UserId, seed.Username, "CREATE_ORDER", "VIEW_ORDERS", "VIEW_ALL_ORDERS", "VIEW_ORDER_DETAILS", "VIEW_ORDER_RETURNS");

        var ordRes = await Client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = seed.PeriodId,
            CustomerId = (int?)null,
            Notes = "فاتورة فلترة",
            Details = new[] { new { UnitId = seed.UnitId, Quantity = 1m } },
            Payments = new[] { new { MethodId = PaymentMethodConsts.Cash, AccountId = 1, CurrencyId = 1, Amount = 1_000_000m, ReferenceNumber = (string?)null, Notes = (string?)null } }
        });
        ordRes.IsSuccessStatusCode.Should().BeTrue(await ordRes.Content.ReadAsStringAsync());
        string receiptNo = JsonDocument.Parse(await ordRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        string today = YemenNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string future = YemenNow.AddDays(5).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        // أ) فلترة كاملة بكل المعاملات على OrdersPaged
        var filteredOrders = await Client.GetAsync(
            $"/api/orders?searchTerm={receiptNo}&periodId={seed.PeriodId}&locationId={seed.LocationId}&paymentStatusId={PaymentStatusConsts.Paid}&fromDate={today}&toDate={today}&isActive=true&pageNumber=1&pageSize=5");
        filteredOrders.StatusCode.Should().Be(HttpStatusCode.OK, await filteredOrders.Content.ReadAsStringAsync());
        JsonDocument.Parse(await filteredOrders.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("totalCount").GetInt32().Should().Be(1);

        // ب) فلترة بتاريخ مستقبلي -> TotalCount == 0 + تصحيح pageNumber > maxPage
        var emptyOrders = await Client.GetAsync($"/api/orders?fromDate={future}&toDate={future}&pageNumber=99&pageSize=0");
        emptyOrders.StatusCode.Should().Be(HttpStatusCode.OK);
        JsonDocument.Parse(await emptyOrders.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("totalCount").GetInt32().Should().Be(0);

        // ج) تفاصيل الفاتورة بالرقم المطبوع
        (await Client.GetAsync($"/api/orders/{receiptNo}")).StatusCode.Should().Be(HttpStatusCode.OK);

        // د) فلاتر مرتجعات المبيعات
        var retFiltered = await Client.GetAsync(
            $"/api/orders/returns?searchTerm=RET-&periodId={seed.PeriodId}&locationId={seed.LocationId}&refundStatusId={PaymentStatusConsts.Paid}&fromDate={today}&toDate={today}&isActive=true&pageNumber=1&pageSize=10");
        retFiltered.StatusCode.Should().Be(HttpStatusCode.OK, await retFiltered.Content.ReadAsStringAsync());
    }

    // 2. اختبار فلاتر الصندوق (CashTransactionsPaged) + الورديات (PeriodsPaged مع hasDifference) + الإجماليات (TotalIn/TotalOut)
    [Fact]
    public async Task CashTransactionsAndPeriodsQueries_WithAllFiltersAndHasDifference_ShouldComputeTotalsAndFilterAccurately()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);
            var expCat = await db.ExpenseCategories.FirstOrDefaultAsync(e => e.IsActive)
                         ?? db.ExpenseCategories.Add(new ExpenseCategory { Name = "فئة فلتر", IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId }).Entity;
            await db.SaveChangesAsync();
            return new { user.UserId, user.Username, register.RegisterId, register.LocationId, expCat.ExpenseCategoryId };
        });

        AuthenticateAs(seed.UserId, seed.Username,
            "OPEN_PERIOD", "CLOSE_PERIOD", "RECORD_CAPITAL_MOVEMENT", "CREATE_EXPENSE",
            "VIEW_CASH_TRANSACTIONS", "VIEW_ALL_PERIODS", "VIEW_PERIOD_BY_ID");

        var openRes = await Client.PostAsJsonAsync("/api/periods/open", new { RegisterId = seed.RegisterId, Name = "وردية بحث", OpeningCashYER = 0m });
        int periodId = JsonDocument.Parse(await openRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        await Client.PostAsJsonAsync("/api/cashtransactions/capital", new { AccountId = 1, MethodId = 1, CurrencyId = 1, OriginalAmount = 10_000m, ExchangeRate = 1m, IsDeposit = true, PeriodId = periodId, Notes = "إيداع" });
        await Client.PostAsJsonAsync("/api/cashtransactions/expenses", new { ExpenseCategoryId = seed.ExpenseCategoryId, AccountId = 1, MethodId = 1, CurrencyId = 1, OriginalAmount = 2_000m, ExchangeRate = 1m, PeriodId = periodId, Notes = "مصروف" });
        await Client.PostAsJsonAsync($"/api/periods/{periodId}/close", new { ActualCashYER = 7_500m, ClosingNotes = "عجز 500" });

        string today = YemenNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        // أ) فلاتر CashTransactionsPaged + فحص GroupBy summary
        var cashRes = await Client.GetAsync(
            $"/api/cashtransactions?accountId=1&methodId=1&currencyId=1&periodId={periodId}&transactionType={TransactionTypes.Expense}&isIncome=false&expenseCategoryId={seed.ExpenseCategoryId}&fromDate={today}&toDate={today}&isActive=true&pageNumber=1&pageSize=10");
        cashRes.StatusCode.Should().Be(HttpStatusCode.OK, await cashRes.Content.ReadAsStringAsync());

        var cashData = JsonDocument.Parse(await cashRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        cashData.GetProperty("totalOutYER").GetDecimal().Should().Be(2_000m);

        // ب) فلاتر PeriodsPaged (بما فيها hasDifference=true و hasDifference=false)
        var diffPeriods = await Client.GetAsync(
            $"/api/periods?searchTerm=بحث&registerId={seed.RegisterId}&locationId={seed.LocationId}&openedByUserId={seed.UserId}&isClosed=true&hasDifference=true&fromDate={today}&toDate={today}&isActive=true&pageNumber=1&pageSize=10");
        diffPeriods.StatusCode.Should().Be(HttpStatusCode.OK, await diffPeriods.Content.ReadAsStringAsync());
        JsonDocument.Parse(await diffPeriods.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("totalCount").GetInt32().Should().BeGreaterThanOrEqualTo(1);

        var balancedPeriods = await Client.GetAsync($"/api/periods?registerId={seed.RegisterId}&isClosed=true&hasDifference=false&fromDate={today}&toDate={today}");
        balancedPeriods.StatusCode.Should().Be(HttpStatusCode.OK);

        // ج) تقرير ملخص الوردية الكامل (PeriodSummary)
        var sumRes = await Client.GetAsync($"/api/periods/{periodId}/summary");
        sumRes.StatusCode.Should().Be(HttpStatusCode.OK, await sumRes.Content.ReadAsStringAsync());
    }

    // 3. اختبار فلاتر المخزون (Balances, Valuation, Logs) والمنتجات (Search) والعروض (TimeStatus) وسندات الدفع (PaymentBatches)
    [Fact]
    public async Task InventoryProductsPromotionsAndBatchesQueries_WithAllFilters_ShouldTranslateAndReturn200Ok()
    {
        var user = await ExecuteDbContextAsync(db => db.Users.FirstAsync(u => u.IsActive));
        var location = await ExecuteDbContextAsync(db => db.Locations.FirstAsync(l => l.IsActive));
        var category = await ExecuteDbContextAsync(db => db.Categories.FirstAsync(c => c.IsActive));

        AuthenticateAs(user.UserId, user.Username,
            "VIEW_INVENTORY_BALANCES", "VIEW_INVENTORY_VALUATION", "VIEW_INVENTORY_LOGS",
            "MANAGE_PRODUCTS_SEARCH", "VIEW_ALL_PROMOTIONS", "VIEW_PAYMENT_BATCHES");

        string today = DateTime.UtcNow.ToString("yyyy-MM-dd");

        string[] filteredRoutes =
        [
            $"/api/inventory/balances?searchTerm=أ&locationId={location.LocationId}&categoryId={category.CategoryId}&onlyLowStock=true&onlyInStock=true&pageNumber=1&pageSize=10",
            $"/api/inventory/balances?onlyInStock=false&pageNumber=1&pageSize=10",
            $"/api/inventory/valuation?searchTerm=أ&categoryId={category.CategoryId}&onlyLowStock=false&pageNumber=1&pageSize=10",
            $"/api/inventory/logs?locationId={location.LocationId}&reasonTypeId={InventoryReasonConsts.Sale}&fromDate={today}&toDate={today}&pageNumber=1&pageSize=10",
            $"/api/products/search?searchTerm=أ&categoryId={category.CategoryId}&isActive=true&pageNumber=1&pageSize=10",
            $"/api/promotions?searchTerm=عرض&timeStatus=ACTIVE_NOW&isActive=true&pageNumber=1&pageSize=10",
            $"/api/promotions?timeStatus=UPCOMING&pageNumber=1&pageSize=10",
            $"/api/promotions?timeStatus=EXPIRED&pageNumber=1&pageSize=10",
            $"/api/paymentbatches?batchType={BatchTypes.CustomerReceipt}&fromDate={today}&toDate={today}&isActive=true&pageNumber=1&pageSize=10"
        ];

        foreach (string route in filteredRoutes)
        {
            var res = await Client.GetAsync(route);
            res.StatusCode.Should().Be(HttpStatusCode.OK, $"فشل استعلام الفلاتر {route}: {await res.Content.ReadAsStringAsync()}");
        }
    }

    // 4. اختبار فلاتر المشتريات ومرتجعات المشتريات والتحويلات المخزنية + عرض تفاصيل تحويل ملغى (IsActive = false)
    [Fact]
    public async Task PurchasesAndTransfersQueries_WithAllFiltersAndCancelledDetails_ShouldWorkAccurately()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var invType = await db.PurchaseInvoiceTypes.FirstAsync(t => t.IsActive);
            var taxClass = await db.TaxClasses.FirstAsync(t => t.IsActive);
            var category = await db.Categories.FirstAsync(c => c.IsActive);
            var locations = await db.Locations.Where(l => l.IsActive).Take(2).ToListAsync();
            if (locations.Count < 2)
            {
                var loc2 = new Location { LocationName = $"فرع استعلام {Guid.NewGuid():N}"[..20], LocationType = locations[0].LocationType, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
                db.Locations.Add(loc2);
                await db.SaveChangesAsync();
                locations.Add(loc2);
            }

            var supplier = new Supplier { Name = $"مورد استعلام {Guid.NewGuid():N}"[..22], Phone = $"77{Random.Shared.Next(1000000, 9999999)}", DefaultCurrencyId = CurrencyConsts.YER, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.Suppliers.Add(supplier);
            var prod = new Product { Name = $"منتج استعلام {Guid.NewGuid():N}"[..22], CategoryId = category.CategoryId, TaxClassId = taxClass.TaxClassId, MinStockLevel = 5m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.Products.Add(prod);
            await db.SaveChangesAsync();

            var unit = new ProductUnit { ProductId = prod.ProductId, UnitName = "حبة", Barcode = $"PQ-{Guid.NewGuid():N}"[..16], PiecesPerUnit = 1m, CurrencyId = 1, SalePrice = 200m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.ProductUnits.Add(unit);
            await db.SaveChangesAsync();

            return new { user.UserId, user.Username, invType.InvoiceTypeId, supplier.SupplierId, unit.UnitId, FromLoc = locations[0].LocationId, ToLoc = locations[1].LocationId };
        });

        AuthenticateAs(seed.UserId, seed.Username,
            "CREATE_PURCHASE_INVOICE", "VIEW_ALL_PURCHASE_INVOICES", "GET_PURCHASE_INVOICE_DETAILS", "VIEW_ALL_PURCHASE_RETURNS",
            "CREATE_TRANSFER_ORDER", "CANCEL_TRANSFER_ORDER", "VIEW_ALL_TRANSFER_ORDERS", "VIEW_TRANSFER_ORDER_DETAILS");

        // 1) إنشاء فاتورة شراء ثم فحص فلاتر المشتريات ومرتجعاتها + Details
        var purRes = await Client.PostAsJsonAsync("/api/Purchases", new
        {
            IdempotencyKey = Guid.NewGuid(),
            InvoiceTypeId = seed.InvoiceTypeId,
            SupplierId = seed.SupplierId,
            LocationId = seed.FromLoc,
            CurrencyId = CurrencyConsts.YER,
            ExchangeRate = 1m,
            PeriodId = (int?)null,
            SupplierInvoiceNo = "SUP-Q1",
            Notes = "فحص استعلام شراء",
            Items = new[] { new { UnitId = seed.UnitId, Quantity = 10m, BonusQuantity = 0m, UnitPrice = 100m, DiscountAmount = 0m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)null } },
            Payments = (object?)null
        });
        string purNo = JsonDocument.Parse(await purRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;
        string today = YemenNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var purPaged = await Client.GetAsync(
            $"/api/Purchases?searchTerm={purNo}&supplierId={seed.SupplierId}&locationId={seed.FromLoc}&currencyId=1&paymentStatusId={PaymentStatusConsts.Credit}&fromDate={today}&toDate={today}&isActive=true&pageNumber=1&pageSize=10");
        purPaged.StatusCode.Should().Be(HttpStatusCode.OK, await purPaged.Content.ReadAsStringAsync());
        JsonDocument.Parse(await purPaged.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("totalCount").GetInt32().Should().Be(1);

        (await Client.GetAsync($"/api/Purchases/returns?searchTerm=PRET-&supplierId={seed.SupplierId}&locationId={seed.FromLoc}&fromDate={today}&toDate={today}&isActive=true&pageNumber=1&pageSize=10")).StatusCode.Should().Be(HttpStatusCode.OK);

        // 2) إنشاء تحويل ثم إلغاؤه، ثم فحص فلاتر التحويلات مع isActive=false وتأكيد ظهور تفاصيل التحويل الملغى!
        var trfRes = await Client.PostAsJsonAsync("/api/transferorders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            FromLocationId = seed.FromLoc,
            ToLocationId = seed.ToLoc,
            Notes = "فحص استعلام تحويل",
            Items = new[] { new { UnitId = seed.UnitId, Quantity = 2m } }
        });
        string trfNo = JsonDocument.Parse(await trfRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;
        int trfId = await ExecuteDbContextAsync(async db => (await db.TransferOrders.FirstAsync(t => t.TransferNumber == trfNo)).TransferId);

        (await Client.PutAsJsonAsync($"/api/transferorders/{trfId}/cancel", new { Reason = "إلغاء للفحص" })).StatusCode.Should().Be(HttpStatusCode.OK);

        var trfPaged = await Client.GetAsync(
            $"/api/transferorders?searchTerm={trfNo}&fromLocationId={seed.FromLoc}&toLocationId={seed.ToLoc}&createdByUserId={seed.UserId}&fromDate={today}&toDate={today}&isActive=false&pageNumber=1&pageSize=10");
        trfPaged.StatusCode.Should().Be(HttpStatusCode.OK, await trfPaged.Content.ReadAsStringAsync());
        JsonDocument.Parse(await trfPaged.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("totalCount").GetInt32().Should().Be(1);

        var trfDetailsRes = await Client.GetAsync($"/api/transferorders/by-number/{trfNo}");
        trfDetailsRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var trfDetailsData = JsonDocument.Parse(await trfDetailsRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        trfDetailsData.GetProperty("isActive").GetBoolean().Should().BeFalse();
        trfDetailsData.GetProperty("items").GetArrayLength().Should().Be(1); // التحقق أن التفاصيل تظهر حتى بعد الإلغاء!
    }

}