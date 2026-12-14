using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.IntegrationTests.Infrastructure;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Api.IntegrationTests.Financial;

public class MultiCurrencyFinancialLifecycleIntegrationTests : IntegrationTestBase
{
    public MultiCurrencyFinancialLifecycleIntegrationTests(CustomWebApplicationFactory factory) : base(factory) { }

    // يفحص دورة الحياة المالية الكاملة لنظام v1.1 (حساب لكل عملة مثل الكريمي + الصندوق #1 متعدد العملات + مصارفة العملات):
    // 1) إنشاء حسابات مخصصة: (خزينة سعودي SAR، بنك دولار USD، بنك يمني YER، بطاقة يمني YER) + حماية منع عملة مخالفة (400)
    // 2) مورد يتعامل بـ USD + SAR + YER (أرصدة افتتاحية + 3 فواتير شراء + مرتجع USD + سداد FIFO من حساب كل عملة!)
    // 3) فاتورة بيع واحدة بـ 3 أصناف (USD + SAR + YER = 60,000) ودفع مختلط بالعملات + مرتجع + قبض عميل
    // 4) مصروف دولار من بنك دولار + مصارفة $100 من بنك دولار -> بنك يمني (POST /api/cashtransactions/exchange)
    // 5) تغيير أسعار الصرف بعد كل العمليات وإثبات ثبات رصيد بنك الدولار ($710.00 بالدولار دون تأثر بالصرف!) وتطابق كل الـ Views وكشوف الحسابات!
    [Fact]
    public async Task FullFinancialLifecycle_WithDedicatedCurrencyAccounts_AndExchange_ShouldMatchAllViewsAndReportsExactly()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);
            var parentIds = await db.Categories.Where(c => c.ParentCategoryId.HasValue).Select(c => c.ParentCategoryId!.Value).Distinct().ToListAsync();
            var leafCat = await db.Categories.FirstAsync(c => c.IsActive && !parentIds.Contains(c.CategoryId));
            var exemptTax = await db.TaxClasses.FirstAsync(t => t.IsActive && t.CalculationType == TaxCalculationTypes.Exempt);
            var invType = await db.PurchaseInvoiceTypes.FirstAsync(t => t.IsActive);
            var salesRetReason = await db.InventoryReasons.FirstAsync(r => r.IsActive && r.IsSalesReturnAllowed);
            var purRetReason = await db.InventoryReasons.FirstAsync(r => r.IsActive && r.IsPurchaseReturnAllowed);

            // حسابات مخصصة بعملاتها (مثل الكريمي/العمقي تماماً!)
            var treasurySar = new FinancialAccount { AccountName = $"خزينة سعودي {Guid.NewGuid():N}"[..22], AccountTypeId = AccountTypeConsts.Cash, BaseCurrencyId = CurrencyConsts.SAR, IsSystem = false, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            var bankUsd = new FinancialAccount { AccountName = $"بنك دولار {Guid.NewGuid():N}"[..22], AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = CurrencyConsts.USD, IsSystem = false, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            var bankYer = new FinancialAccount { AccountName = $"بنك يمني {Guid.NewGuid():N}"[..22], AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = CurrencyConsts.YER, IsSystem = false, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            var bankSar = new FinancialAccount { AccountName = $"بنك سعودي {Guid.NewGuid():N}"[..22], AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = CurrencyConsts.SAR, IsSystem = false, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            var cardYer = new FinancialAccount { AccountName = $"بطاقة يمني {Guid.NewGuid():N}"[..22], AccountTypeId = AccountTypeConsts.Credit, BaseCurrencyId = CurrencyConsts.YER, IsSystem = false, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.FinancialAccounts.AddRange(treasurySar, bankUsd, bankYer, bankSar, cardYer);

            var expCat = await db.ExpenseCategories.FirstOrDefaultAsync(e => e.IsActive);
            if (expCat == null)
            {
                expCat = new ExpenseCategory { Name = "مصروف عملات", IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
                db.ExpenseCategories.Add(expCat);
            }

            var supplier = new Supplier { Name = $"مورد 3 عملات {Guid.NewGuid():N}"[..22], Phone = $"77{Random.Shared.Next(1000000, 9999999)}", DefaultCurrencyId = CurrencyConsts.YER, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            var customer = new Customer { Name = $"عميل 3 عملات {Guid.NewGuid():N}"[..22], Phone = $"77{Random.Shared.Next(1000000, 9999999)}", DefaultCurrencyId = CurrencyConsts.YER, CreditLimit = 500_000m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.Suppliers.Add(supplier);
            db.Customers.Add(customer);

            var prodUsd = new Product { Name = $"منتج دولار {Guid.NewGuid():N}"[..22], CategoryId = leafCat.CategoryId, TaxClassId = exemptTax.TaxClassId, MinStockLevel = 1m, IsReturnable = true, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            var prodSar = new Product { Name = $"منتج سعودي {Guid.NewGuid():N}"[..22], CategoryId = leafCat.CategoryId, TaxClassId = exemptTax.TaxClassId, MinStockLevel = 1m, IsReturnable = true, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            var prodYer = new Product { Name = $"منتج يمني {Guid.NewGuid():N}"[..22], CategoryId = leafCat.CategoryId, TaxClassId = exemptTax.TaxClassId, MinStockLevel = 1m, IsReturnable = true, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.Products.AddRange(prodUsd, prodSar, prodYer);
            await db.SaveChangesAsync();

            var unitUsd = new ProductUnit { ProductId = prodUsd.ProductId, UnitName = "حبة", Barcode = $"V1U-{Guid.NewGuid():N}"[..16], PiecesPerUnit = 1m, CurrencyId = CurrencyConsts.USD, SalePrice = 20m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            var unitSar = new ProductUnit { ProductId = prodSar.ProductId, UnitName = "حبة", Barcode = $"V1S-{Guid.NewGuid():N}"[..16], PiecesPerUnit = 1m, CurrencyId = CurrencyConsts.SAR, SalePrice = 50m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            var unitYer = new ProductUnit { ProductId = prodYer.ProductId, UnitName = "حبة", Barcode = $"V1Y-{Guid.NewGuid():N}"[..16], PiecesPerUnit = 1m, CurrencyId = CurrencyConsts.YER, SalePrice = 10_000m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.ProductUnits.AddRange(unitUsd, unitSar, unitYer);
            await db.SaveChangesAsync();

            var oldRates = await db.ExchangeRates.Where(e => e.IsCurrent && (e.CurrencyId == CurrencyConsts.USD || e.CurrencyId == CurrencyConsts.SAR)).ToListAsync();
            foreach (var r in oldRates) { r.IsCurrent = false; r.EndDate = r.EffectiveDate > DateTime.UtcNow ? r.EffectiveDate : DateTime.UtcNow; }

            db.ExchangeRates.AddRange(
                new ExchangeRate { CurrencyId = CurrencyConsts.USD, RateToLocal = 1_500m, EffectiveDate = DateTime.UtcNow.AddDays(-1), IsCurrent = true, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId },
                new ExchangeRate { CurrencyId = CurrencyConsts.SAR, RateToLocal = 400m, EffectiveDate = DateTime.UtcNow.AddDays(-1), IsCurrent = true, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId });

            await db.SaveChangesAsync();

            return new
            {
                user.UserId,
                user.Username,
                register.RegisterId,
                register.LocationId,
                TreasurySarId = treasurySar.AccountId,
                BankUsdId = bankUsd.AccountId,
                BankYerId = bankYer.AccountId,
                BankSarId = bankSar.AccountId,
                CardYerId = cardYer.AccountId,
                expCat.ExpenseCategoryId,
                supplier.SupplierId,
                customer.CustomerId,
                UnitUsdId = unitUsd.UnitId,
                UnitSarId = unitSar.UnitId,
                UnitYerId = unitYer.UnitId,
                invType.InvoiceTypeId,
                SalesRetReasonId = salesRetReason.ReasonTypeId,
                PurRetReasonId = purRetReason.ReasonTypeId
            };
        });

        using (var scope = Factory.Services.CreateScope())
            scope.ServiceProvider.GetRequiredService<IExchangeRateCacheService>().ClearCache();

        AuthenticateAs(seed.UserId, seed.Username,
            "OPEN_PERIOD", "CLOSE_PERIOD", "ADD_EXCHANGE_RATE",
            "RECORD_CAPITAL_MOVEMENT", "CREATE_EXPENSE", "TRANSFER_CASH",
            "CREATE_OPENING_BALANCE", "CREATE_PURCHASE_INVOICE", "CREATE_PURCHASE_RETURN", "CREATE_SUPPLIER_PAYMENT",
            "CREATE_ORDER", "CREATE_ORDER_RETURN", "CREATE_CUSTOMER_RECEIPT",
            "VIEW_ACCOUNT_STATEMENT_REPORT", "VIEW_CUSTOMER_STATEMENT_REPORT", "VIEW_SUPPLIER_STATEMENT_REPORT");

        // 1) فتح وردية (افتتاحي 50,000 YER) + تمويل كل حساب بعملته + التحقق من رفض عملة مخالفة!
        var openRes = await Client.PostAsJsonAsync("/api/periods/open", new { RegisterId = seed.RegisterId, Name = "وردية v1.1", OpeningCashYER = 50_000m });
        openRes.StatusCode.Should().Be(HttpStatusCode.Created);
        int periodId = JsonDocument.Parse(await openRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        // رفض إيداع سعودي داخل بنك الدولار (400 BadRequest!)
        (await Client.PostAsJsonAsync("/api/cashtransactions/capital", new
        {
            AccountId = seed.BankUsdId,
            MethodId = PaymentMethodConsts.BankTransfer,
            CurrencyId = CurrencyConsts.SAR,
            OriginalAmount = 100m,
            ExchangeRate = (decimal?)null,
            IsDeposit = true,
            PeriodId = (int?)null,
            ReferenceNumber = $"DENY-{Guid.NewGuid():N}"[..14],
            Notes = "عملة مخالفة"
        })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // إيداع +1,000 USD وسحب -100 USD في بنك الدولار -> المتبقي +900 USD
        (await Client.PostAsJsonAsync("/api/cashtransactions/capital", new { AccountId = seed.BankUsdId, MethodId = PaymentMethodConsts.BankTransfer, CurrencyId = CurrencyConsts.USD, OriginalAmount = 1_000m, ExchangeRate = (decimal?)null, IsDeposit = true, PeriodId = (int?)null, ReferenceNumber = $"U1-{Guid.NewGuid():N}"[..14], Notes = "رأس مال دولار" })).StatusCode.Should().Be(HttpStatusCode.Created);
        (await Client.PostAsJsonAsync("/api/cashtransactions/capital", new { AccountId = seed.BankUsdId, MethodId = PaymentMethodConsts.BankTransfer, CurrencyId = CurrencyConsts.USD, OriginalAmount = 100m, ExchangeRate = (decimal?)null, IsDeposit = false, PeriodId = (int?)null, ReferenceNumber = $"U2-{Guid.NewGuid():N}"[..14], Notes = "سحب دولار" })).StatusCode.Should().Be(HttpStatusCode.Created);

        // إيداع +2,000 SAR في خزينة السعودي، و +200,000 YER في بنك اليمني
        (await Client.PostAsJsonAsync("/api/cashtransactions/capital", new { AccountId = seed.TreasurySarId, MethodId = PaymentMethodConsts.Cash, CurrencyId = CurrencyConsts.SAR, OriginalAmount = 2_000m, ExchangeRate = (decimal?)null, IsDeposit = true, PeriodId = (int?)null, ReferenceNumber = (string?)null, Notes = "رأس مال سعودي" })).StatusCode.Should().Be(HttpStatusCode.Created);
        (await Client.PostAsJsonAsync("/api/cashtransactions/capital", new { AccountId = seed.BankYerId, MethodId = PaymentMethodConsts.BankTransfer, CurrencyId = CurrencyConsts.YER, OriginalAmount = 200_000m, ExchangeRate = 1m, IsDeposit = true, PeriodId = (int?)null, ReferenceNumber = $"Y1-{Guid.NewGuid():N}"[..14], Notes = "رأس مال يمني" })).StatusCode.Should().Be(HttpStatusCode.Created);

        // 2) المورد بـ 3 عملات: أرصدة افتتاحية USD(100) + SAR(500) + مشتريات من حساب كل عملة + مرتجع USD + سداد FIFO
        (await Client.PostAsJsonAsync($"/api/suppliers/{seed.SupplierId}/opening-balances", new { CurrencyId = CurrencyConsts.USD, Amount = 100m })).IsSuccessStatusCode.Should().BeTrue();
        (await Client.PostAsJsonAsync($"/api/suppliers/{seed.SupplierId}/opening-balances", new { CurrencyId = CurrencyConsts.SAR, Amount = 500m })).IsSuccessStatusCode.Should().BeTrue();

        var purUsdRes = await Client.PostAsJsonAsync("/api/purchases", new
        {
            IdempotencyKey = Guid.NewGuid(),
            InvoiceTypeId = seed.InvoiceTypeId,
            SupplierId = seed.SupplierId,
            LocationId = seed.LocationId,
            PeriodId = (int?)null,
            CurrencyId = CurrencyConsts.USD,
            ExchangeRate = (decimal?)null,
            SupplierInvoiceNo = $"V1-PU-{Guid.NewGuid():N}"[..16],
            Notes = "شراء دولار",
            Items = new[] { new { UnitId = seed.UnitUsdId, Quantity = 10m, BonusQuantity = 0m, UnitPrice = 10m, DiscountAmount = 0m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)null } },
            Payments = new[] { new { MethodId = PaymentMethodConsts.BankTransfer, AccountId = seed.BankUsdId, Amount = 40m, ReferenceNumber = $"PU-{Guid.NewGuid():N}"[..16] } }
        });
        purUsdRes.StatusCode.Should().Be(HttpStatusCode.Created);
        string purUsdNo = JsonDocument.Parse(await purUsdRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        (await Client.PostAsJsonAsync("/api/purchases", new
        {
            IdempotencyKey = Guid.NewGuid(),
            InvoiceTypeId = seed.InvoiceTypeId,
            SupplierId = seed.SupplierId,
            LocationId = seed.LocationId,
            PeriodId = (int?)null,
            CurrencyId = CurrencyConsts.SAR,
            ExchangeRate = (decimal?)null,
            SupplierInvoiceNo = $"V1-PS-{Guid.NewGuid():N}"[..16],
            Notes = "شراء سعودي",
            Items = new[] { new { UnitId = seed.UnitSarId, Quantity = 10m, BonusQuantity = 0m, UnitPrice = 20m, DiscountAmount = 0m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)null } },
            Payments = (object?)null
        })).StatusCode.Should().Be(HttpStatusCode.Created);

        (await Client.PostAsJsonAsync("/api/purchases", new
        {
            IdempotencyKey = Guid.NewGuid(),
            InvoiceTypeId = seed.InvoiceTypeId,
            SupplierId = seed.SupplierId,
            LocationId = seed.LocationId,
            PeriodId = (int?)null,
            CurrencyId = CurrencyConsts.YER,
            ExchangeRate = 1m,
            SupplierInvoiceNo = $"V1-PY-{Guid.NewGuid():N}"[..16],
            Notes = "شراء يمني",
            Items = new[] { new { UnitId = seed.UnitYerId, Quantity = 10m, BonusQuantity = 0m, UnitPrice = 5_000m, DiscountAmount = 0m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)null } },
            Payments = new[] { new { MethodId = PaymentMethodConsts.BankTransfer, AccountId = seed.BankYerId, Amount = 50_000m, ReferenceNumber = $"PY-{Guid.NewGuid():N}"[..16] } }
        })).StatusCode.Should().Be(HttpStatusCode.Created);

        var purUsdInfo = await ExecuteDbContextAsync(async db =>
        {
            var inv = await db.PurchaseInvoices.Include(i => i.PurchaseInvoiceDetails).FirstAsync(i => i.InvoiceNumber == purUsdNo);
            return new { inv.InvoiceId, DetailId = inv.PurchaseInvoiceDetails.First().DetailId };
        });

        (await Client.PostAsJsonAsync("/api/purchases/returns", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PurchaseInvoiceId = purUsdInfo.InvoiceId,
            LocationId = seed.LocationId,
            PeriodId = (int?)null,
            CashRefundAccountId = (int?)null,
            CashRefundMethodId = (int?)null,
            CashRefundReferenceNumber = (string?)null,
            Notes = "مرتجع دولار",
            Items = new[] { new { DetailId = purUsdInfo.DetailId, ReasonTypeId = seed.PurRetReasonId, QuantityReturned = 2m } }
        })).StatusCode.Should().Be(HttpStatusCode.Created);

        // سداد مورد FIFO من حساب كل عملة (USD من BankUsd، و SAR من TreasurySar)
        (await Client.PostAsJsonAsync($"/api/suppliers/{seed.SupplierId}/payments", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = (int?)null,
            CurrencyId = CurrencyConsts.USD,
            ExchangeRate = (decimal?)null,
            Notes = "سداد دولار",
            Payments = new[] { new { MethodId = PaymentMethodConsts.BankTransfer, AccountId = seed.BankUsdId, Amount = 120m, ReferenceNumber = $"SPU-{Guid.NewGuid():N}"[..16] } },
            SpecificInvoiceIdsToPay = Array.Empty<int>()
        })).StatusCode.Should().Be(HttpStatusCode.Created);

        (await Client.PostAsJsonAsync($"/api/suppliers/{seed.SupplierId}/payments", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = (int?)null,
            CurrencyId = CurrencyConsts.SAR,
            ExchangeRate = (decimal?)null,
            Notes = "سداد سعودي",
            Payments = new[] { new { MethodId = PaymentMethodConsts.Cash, AccountId = seed.TreasurySarId, Amount = 600m, ReferenceNumber = (string?)null } },
            SpecificInvoiceIdsToPay = Array.Empty<int>()
        })).StatusCode.Should().Be(HttpStatusCode.Created);

        // 3) فاتورة بيع واحدة بـ 3 عملات أصناف (60,000 YER) + دفع مختلط (10 USD كاش بالدرج + 25 SAR لبنك السعودي + 15,000 YER بطاقة) + مرتجع + قبض SAR لبنك السعودي
        var orderRes = await Client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = periodId,
            CustomerId = seed.CustomerId,
            Notes = "بيع 3 عملات v1.1",
            Details = new[] { new { UnitId = seed.UnitUsdId, Quantity = 1m }, new { UnitId = seed.UnitSarId, Quantity = 1m }, new { UnitId = seed.UnitYerId, Quantity = 1m } },
            Payments = new object[]
            {
                new { MethodId = PaymentMethodConsts.Cash, AccountId = SystemAccountConsts.MainCashAccountId, CurrencyId = CurrencyConsts.USD, Amount = 10m, ReferenceNumber = (string?)null, Notes = "كاش دولار بالدرج" },
                new { MethodId = PaymentMethodConsts.BankTransfer, AccountId = seed.BankSarId, CurrencyId = CurrencyConsts.SAR, Amount = 25m, ReferenceNumber = $"OB-{Guid.NewGuid():N}"[..16], Notes = "بنك سعودي" },
                new { MethodId = PaymentMethodConsts.CreditCard, AccountId = seed.CardYerId, CurrencyId = CurrencyConsts.YER, Amount = 15_000m, ReferenceNumber = $"OC-{Guid.NewGuid():N}"[..16], Notes = "بطاقة يمني" }
            }
        });
        orderRes.IsSuccessStatusCode.Should().BeTrue(await orderRes.Content.ReadAsStringAsync());
        string recNo = JsonDocument.Parse(await orderRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        var ordInfo = await ExecuteDbContextAsync(async db =>
        {
            var o = await db.Orders.Include(x => x.OrderDetails).FirstAsync(x => x.ReceiptNumber == recNo);
            return new { o.OrderId, o.OrderDate, YerDetailId = o.OrderDetails.Single(d => d.UnitId == seed.UnitYerId).OrderDetailId };
        });

        (await Client.PostAsJsonAsync($"/api/orders/{ordInfo.OrderId}/returns", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = periodId,
            Notes = "مرتجع",
            Items = new[] { new { OrderDetailId = ordInfo.YerDetailId, QuantityReturned = 1m, DamagedQuantity = 0m, ReasonTypeId = seed.SalesRetReasonId } }
        })).StatusCode.Should().Be(HttpStatusCode.Created);

        (await Client.PostAsJsonAsync($"/api/customers/{seed.CustomerId}/receipts", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = periodId,
            Notes = "سند قبض سعودي",
            Payments = new[] { new { MethodId = PaymentMethodConsts.BankTransfer, AccountId = seed.BankSarId, CurrencyId = CurrencyConsts.SAR, Amount = 25m, ReferenceNumber = $"CR-{Guid.NewGuid():N}"[..16] } },
            SpecificInvoiceIdsToPay = Array.Empty<int>()
        })).StatusCode.Should().Be(HttpStatusCode.OK);

        // 4) مصروف 20 USD من بنك الدولار + تحويل 100 SAR من خزينة السعودي لبنك السعودي + مصارفة $100 من بنك الدولار -> 155,000 YER إلى بنك اليمني!
        (await Client.PostAsJsonAsync("/api/cashtransactions/expenses", new
        {
            ExpenseCategoryId = seed.ExpenseCategoryId,
            AccountId = seed.BankUsdId,
            MethodId = PaymentMethodConsts.BankTransfer,
            CurrencyId = CurrencyConsts.USD,
            OriginalAmount = 20m,
            ExchangeRate = (decimal?)null,
            PeriodId = (int?)null,
            ReferenceNumber = $"EXU-{Guid.NewGuid():N}"[..16],
            Notes = "مصروف دولار"
        })).StatusCode.Should().Be(HttpStatusCode.Created);

        (await Client.PostAsJsonAsync("/api/cashtransactions/transfers", new
        {
            FromAccountId = seed.TreasurySarId,
            ToAccountId = seed.BankSarId,
            MethodId = PaymentMethodConsts.Cash,
            CurrencyId = CurrencyConsts.SAR,
            OriginalAmount = 100m,
            ExchangeRate = (decimal?)null,
            PeriodId = (int?)null,
            ReferenceNumber = (string?)null,
            Notes = "تحويل سعودي بين حسابين سعوديين"
        })).StatusCode.Should().Be(HttpStatusCode.Created);

        var fxRes = await Client.PostAsJsonAsync("/api/cashtransactions/exchange", new
        {
            FromAccountId = seed.BankUsdId,
            ToAccountId = seed.BankYerId,
            MethodId = PaymentMethodConsts.BankTransfer,
            FromCurrencyId = CurrencyConsts.USD,
            FromAmount = 100m,
            ToCurrencyId = CurrencyConsts.YER,
            ToAmount = 155_000m,
            PeriodId = (int?)null,
            ReferenceNumber = $"FX-{Guid.NewGuid():N}"[..16],
            Notes = "مصارفة 100 دولار إلى يمني بصرف 1550"
        });
        fxRes.StatusCode.Should().Be(HttpStatusCode.Created, await fxRes.Content.ReadAsStringAsync());

        // 5) تغيير الصرف إلى 2000 للدولار وإغلاق الوردية -> بنك الدولار لا يتأثر نهائياً: 1000 - 100 - 40 - 120 - 20 - 100 = 620.00 USD بالضبط!
        (await Client.PostAsJsonAsync($"/api/currencies/{CurrencyConsts.USD}/exchange-rates", new { CurrencyId = CurrencyConsts.USD, RateToLocal = 2_000m })).IsSuccessStatusCode.Should().BeTrue();
        (await Client.PostAsJsonAsync($"/api/periods/{periodId}/close", new { ActualCashYER = 65_000m, ClosingNotes = "إغلاق مطابق" })).StatusCode.Should().Be(HttpStatusCode.OK);

        // 6) التحقق من أرصدة كل الحسابات بعملاتها الحقيقية في View_FinancialAccountDetails + كشوف الحسابات!
        await ExecuteDbContextAsync(async db =>
        {
            var vUsd = await db.ViewFinancialAccountDetails.FirstAsync(v => v.AccountId == seed.BankUsdId);
            var vSarTreas = await db.ViewFinancialAccountDetails.FirstAsync(v => v.AccountId == seed.TreasurySarId);
            var vSarBank = await db.ViewFinancialAccountDetails.FirstAsync(v => v.AccountId == seed.BankSarId);
            var vYerBank = await db.ViewFinancialAccountDetails.FirstAsync(v => v.AccountId == seed.BankYerId);

            vUsd.CurrencyCode.Should().Be("USD");
            vUsd.NetBalance.Should().Be(620m, "رصيد بنك الدولار بالدولار لا يتأثر بتغير سعر الصرف!");

            vSarTreas.CurrencyCode.Should().Be("SAR");
            vSarTreas.NetBalance.Should().Be(1_300m); // 2000 - 600 - 100

            vSarBank.CurrencyCode.Should().Be("SAR");
            vSarBank.NetBalance.Should().Be(150m);    // +25 + 25 + 100

            vYerBank.CurrencyCode.Should().Be("YER");
            vYerBank.NetBalance.Should().Be(305_000m); // 200k - 50k + 155k
        });

        string fromStr = ordInfo.OrderDate.AddDays(-2).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string toStr = ordInfo.OrderDate.AddDays(2).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var usdStmt = JsonDocument.Parse(await (await Client.GetAsync($"/api/reports/account-statement?accountId={seed.BankUsdId}&fromDate={fromStr}&toDate={toStr}")).Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        usdStmt.GetProperty("accountCurrencyCode").GetString().Should().Be("USD");
        usdStmt.GetProperty("closingBalanceInAccountCurrency").GetDecimal().Should().Be(620m);
    }
}